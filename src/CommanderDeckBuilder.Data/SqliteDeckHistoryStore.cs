using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using CommanderDeckBuilder.Core;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Data;

/// \brief The canonical JSON of a deck snapshot (DeckCommits.SnapshotJson).
public static class DeckSnapshotJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };

    /// \brief Writes a snapshot as JSON (entries in canonical order, zones by name).
    public static string Serialize(DeckSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return JsonSerializer.Serialize(snapshot.Entries, Options);
    }

    /// \brief Reads a snapshot back from JSON.
    public static DeckSnapshot Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var entries = JsonSerializer.Deserialize<SnapshotEntry[]>(json, Options) ?? [];
        return DeckSnapshot.FromEntries(entries);
    }
}

/// \brief Deck history in SQLite: DeckCommits (immutable commits) and DeckBranches (HEAD of main).
public sealed class SqliteDeckHistoryStore : IDeckHistoryStore
{
    private const string SelectCommit = """
        SELECT CommitId, DeckId, ParentCommitId, BranchName, CommitMessage, TimestampUtc, SnapshotJson
        FROM DeckCommits
        """;

    private readonly LocalStoragePaths _paths;

    /// \brief Creates the store.
    /// \param paths The local storage paths.
    public SqliteDeckHistoryStore(LocalStoragePaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = paths;
    }

    /// <inheritdoc />
    public async Task<DeckCommit?> GetHeadAsync(Guid deckId, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        return await QueryOneAsync(connection, SelectCommit + """

            WHERE CommitId = (SELECT HeadCommitId FROM DeckBranches WHERE DeckId = @DeckId AND BranchName = @Branch)
            """, new { DeckId = Key(deckId), Branch = DeckVersionControlService.MainBranch }, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<DeckCommit?> GetAsync(Guid deckId, string commitId, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        return await QueryOneAsync(connection, SelectCommit + " WHERE DeckId = @DeckId AND CommitId = @CommitId",
            new { DeckId = Key(deckId), CommitId = commitId }, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<DeckCommit>> ListAsync(Guid deckId, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        return await ChainAsync(connection, null, deckId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task AppendAsync(DeckCommit commit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(commit);
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO DeckCommits (CommitId, DeckId, ParentCommitId, BranchName, CommitMessage, TimestampUtc, SnapshotJson)
            VALUES (@CommitId, @DeckId, @ParentCommitId, @BranchName, @CommitMessage, @TimestampUtc, @SnapshotJson)
            """,
            new
            {
                CommitId = commit.Id,
                DeckId = Key(commit.DeckId),
                ParentCommitId = commit.ParentId,
                BranchName = commit.Branch,
                CommitMessage = commit.Message,
                TimestampUtc = commit.TimestampUtc.UtcDateTime.ToString("O", CultureInfo.InvariantCulture),
                SnapshotJson = DeckSnapshotJson.Serialize(commit.Snapshot),
            },
            transaction,
            cancellationToken: cancellationToken));
        await SetHeadAsync(connection, transaction, commit.DeckId, commit.Branch, commit.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task ResetHeadAsync(Guid deckId, string commitId, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        var history = await ChainAsync(connection, transaction, deckId, cancellationToken);
        if (history.All(commit => commit.Id != commitId))
        {
            throw new InvalidOperationException("The commit is not in the history of main.");
        }

        var newer = history.TakeWhile(commit => commit.Id != commitId).Select(commit => commit.Id).ToArray();
        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM DeckCommits WHERE DeckId = @DeckId AND CommitId IN @Newer",
            new { DeckId = Key(deckId), Newer = newer },
            transaction,
            cancellationToken: cancellationToken));
        await SetHeadAsync(connection, transaction, deckId, DeckVersionControlService.MainBranch, commitId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid deckId, string commitId, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        var history = await ChainAsync(connection, transaction, deckId, cancellationToken);
        var commit = history.FirstOrDefault(candidate => candidate.Id == commitId)
            ?? throw new InvalidOperationException("The commit is not in the history of main.");
        var arguments = new { DeckId = Key(deckId), CommitId = commitId, commit.ParentId };
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE DeckCommits SET ParentCommitId = @ParentId WHERE DeckId = @DeckId AND ParentCommitId = @CommitId",
            arguments, transaction, cancellationToken: cancellationToken));
        if (history[0].Id == commitId && commit.ParentId is not null)
        {
            await SetHeadAsync(connection, transaction, deckId, DeckVersionControlService.MainBranch, commit.ParentId, cancellationToken);
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM DeckCommits WHERE DeckId = @DeckId AND CommitId = @CommitId",
            arguments, transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
    }

    private static Task SetHeadAsync(SqliteConnection connection, SqliteTransaction transaction, Guid deckId, string branch, string commitId, CancellationToken cancellationToken) =>
        connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO DeckBranches (DeckId, BranchName, HeadCommitId) VALUES (@DeckId, @Branch, @Head)
            ON CONFLICT (DeckId, BranchName) DO UPDATE SET HeadCommitId = excluded.HeadCommitId
            """,
            new { DeckId = Key(deckId), Branch = branch, Head = commitId },
            transaction,
            cancellationToken: cancellationToken));

    /// \brief The history of main: HEAD, then each parent in turn.
    private static async Task<IReadOnlyList<DeckCommit>> ChainAsync(SqliteConnection connection, SqliteTransaction? transaction, Guid deckId, CancellationToken cancellationToken)
    {
        var rows = (await connection.QueryAsync<CommitRow>(new CommandDefinition(
            SelectCommit + " WHERE DeckId = @DeckId", new { DeckId = Key(deckId) }, transaction, cancellationToken: cancellationToken)))
            .ToDictionary(row => row.CommitId, StringComparer.Ordinal);
        var head = await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT HeadCommitId FROM DeckBranches WHERE DeckId = @DeckId AND BranchName = @Branch",
            new { DeckId = Key(deckId), Branch = DeckVersionControlService.MainBranch },
            transaction,
            cancellationToken: cancellationToken));

        var history = new List<DeckCommit>();
        for (var id = head; id is not null && rows.TryGetValue(id, out var row); id = row.ParentCommitId)
        {
            history.Add(ToCommit(row));
        }

        return history;
    }

    private static async Task<DeckCommit?> QueryOneAsync(SqliteConnection connection, string sql, object arguments, CancellationToken cancellationToken)
    {
        var row = await connection.QuerySingleOrDefaultAsync<CommitRow>(new CommandDefinition(sql, arguments, cancellationToken: cancellationToken));
        return row is null ? null : ToCommit(row);
    }

    private static DeckCommit ToCommit(CommitRow row) => new(
        row.CommitId,
        Guid.Parse(row.DeckId),
        row.ParentCommitId,
        row.BranchName,
        row.CommitMessage,
        DateTimeOffset.Parse(row.TimestampUtc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal),
        DeckSnapshotJson.Deserialize(row.SnapshotJson));

    private static string Key(Guid deckId) => deckId.ToString("D");

    private async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_paths.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    /// \brief The SQLite row shape of DeckCommits.
    private sealed class CommitRow
    {
        public string CommitId { get; set; } = string.Empty;
        public string DeckId { get; set; } = string.Empty;
        public string? ParentCommitId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public string CommitMessage { get; set; } = string.Empty;
        public string TimestampUtc { get; set; } = string.Empty;
        public string SnapshotJson { get; set; } = string.Empty;
    }
}
