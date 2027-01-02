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

/// \brief Deck history in SQLite: DeckCommits (immutable commits) and DeckBranches (the HEAD of each branch).
public sealed class SqliteDeckHistoryStore : IDeckHistoryStore
{
    private const string SelectCommit = """
        SELECT CommitId, DeckId, ParentCommitId, BranchName, CommitMessage, TimestampUtc, SnapshotJson,
            (SELECT MergedCommitId FROM DeckMerges WHERE DeckMerges.CommitId = DeckCommits.CommitId) AS MergeParentId
        FROM DeckCommits
        """;

    /// \brief The name of the current branch of @DeckId.
    private const string CurrentBranch =
        $"COALESCE((SELECT BranchName FROM DeckCurrentBranches WHERE DeckId = @DeckId), '{DeckVersionControlService.MainBranch}')";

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
        return await QueryOneAsync(connection, SelectCommit + $"""

            WHERE CommitId = (SELECT HeadCommitId FROM DeckBranches WHERE DeckId = @DeckId AND BranchName = {CurrentBranch})
            """, new { DeckId = Key(deckId) }, cancellationToken);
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
        if (commit.MergeParentId is not null)
        {
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT INTO DeckMerges (CommitId, MergedCommitId) VALUES (@Id, @MergeParentId)",
                new { commit.Id, commit.MergeParentId }, transaction, cancellationToken: cancellationToken));
        }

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
            throw new InvalidOperationException("The commit is not in the history of this branch.");
        }

        await SetHeadAsync(connection, transaction, deckId, await CurrentBranchAsync(connection, transaction, deckId, cancellationToken), commitId, cancellationToken);
        await DeleteUnreachableAsync(connection, transaction, deckId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid deckId, string commitId, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        var history = await ChainAsync(connection, transaction, deckId, cancellationToken);
        var commit = history.FirstOrDefault(candidate => candidate.Id == commitId)
            ?? throw new InvalidOperationException("The commit is not in the history of this branch.");
        var arguments = new { DeckId = Key(deckId), CommitId = commitId, commit.ParentId };
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE DeckCommits SET ParentCommitId = @ParentId WHERE DeckId = @DeckId AND ParentCommitId = @CommitId",
            arguments, transaction, cancellationToken: cancellationToken));
        if (commit.ParentId is not null)
        {
            // Any branch may share the commit, as its HEAD or through a merge.
            await connection.ExecuteAsync(new CommandDefinition(
                """
                UPDATE DeckBranches SET HeadCommitId = @ParentId WHERE DeckId = @DeckId AND HeadCommitId = @CommitId;
                UPDATE DeckMerges SET MergedCommitId = @ParentId WHERE MergedCommitId = @CommitId;
                """,
                arguments, transaction, cancellationToken: cancellationToken));
        }

        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM DeckMerges WHERE CommitId = @CommitId; DELETE FROM DeckCommits WHERE DeckId = @DeckId AND CommitId = @CommitId",
            arguments, transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<DeckCommit>> ListAllAsync(Guid deckId, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        return await AllAsync(connection, null, deckId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<string> GetCurrentBranchAsync(Guid deckId, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        return await CurrentBranchAsync(connection, null, deckId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<DeckBranchHead>> ListBranchesAsync(Guid deckId, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        return await BranchesAsync(connection, null, deckId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task CreateBranchAsync(Guid deckId, string name, string headCommitId, DeckSnapshot leftWorkingCopy, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(leftWorkingCopy);
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        await SetHeadAsync(connection, transaction, deckId, name, headCommitId, cancellationToken);
        await LeaveForAsync(connection, transaction, deckId, name, leftWorkingCopy, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<DeckSnapshot?> SwitchBranchAsync(Guid deckId, string name, DeckSnapshot leftWorkingCopy, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(leftWorkingCopy);
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        var draft = await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT SnapshotJson FROM DeckBranchDrafts WHERE DeckId = @DeckId AND BranchName = @Name",
            new { DeckId = Key(deckId), Name = name }, transaction, cancellationToken: cancellationToken));
        await LeaveForAsync(connection, transaction, deckId, name, leftWorkingCopy, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return draft is null ? null : DeckSnapshotJson.Deserialize(draft);
    }

    /// <inheritdoc />
    public async Task DeleteBranchAsync(Guid deckId, string name, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            DELETE FROM DeckBranches WHERE DeckId = @DeckId AND BranchName = @Name;
            DELETE FROM DeckBranchDrafts WHERE DeckId = @DeckId AND BranchName = @Name;
            """,
            new { DeckId = Key(deckId), Name = name }, transaction, cancellationToken: cancellationToken));
        await DeleteUnreachableAsync(connection, transaction, deckId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// \brief Keeps the working copy of the current branch, then makes another one current.
    private static async Task LeaveForAsync(SqliteConnection connection, SqliteTransaction transaction, Guid deckId, string name, DeckSnapshot workingCopy, CancellationToken cancellationToken)
    {
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO DeckBranchDrafts (DeckId, BranchName, SnapshotJson) VALUES (@DeckId, @Left, @Draft)
            ON CONFLICT (DeckId, BranchName) DO UPDATE SET SnapshotJson = excluded.SnapshotJson;
            INSERT INTO DeckCurrentBranches (DeckId, BranchName) VALUES (@DeckId, @Name)
            ON CONFLICT (DeckId) DO UPDATE SET BranchName = excluded.BranchName;
            """,
            new
            {
                DeckId = Key(deckId),
                Left = await CurrentBranchAsync(connection, transaction, deckId, cancellationToken),
                Draft = DeckSnapshotJson.Serialize(workingCopy),
                Name = name,
            },
            transaction,
            cancellationToken: cancellationToken));
    }

    /// \brief Deletes the commits that no branch has any more, neither in its history nor through a merge.
    private static async Task DeleteUnreachableAsync(SqliteConnection connection, SqliteTransaction transaction, Guid deckId, CancellationToken cancellationToken)
    {
        var commits = await AllAsync(connection, transaction, deckId, cancellationToken);
        var graph = new CommitGraph(commits);
        var kept = (await BranchesAsync(connection, transaction, deckId, cancellationToken))
            .SelectMany(branch => graph.ReachableFrom(branch.HeadCommitId))
            .ToHashSet(StringComparer.Ordinal);
        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM DeckMerges WHERE CommitId = @Id; DELETE FROM DeckCommits WHERE CommitId = @Id",
            commits.Where(commit => !kept.Contains(commit.Id)).Select(commit => new { commit.Id }).ToArray(),
            transaction,
            cancellationToken: cancellationToken));
    }

    private static async Task<IReadOnlyList<DeckCommit>> AllAsync(SqliteConnection connection, SqliteTransaction? transaction, Guid deckId, CancellationToken cancellationToken) =>
        (await connection.QueryAsync<CommitRow>(new CommandDefinition(
            SelectCommit + " WHERE DeckId = @DeckId", new { DeckId = Key(deckId) }, transaction, cancellationToken: cancellationToken)))
        .Select(ToCommit)
        .ToArray();

    private static async Task<IReadOnlyList<DeckBranchHead>> BranchesAsync(SqliteConnection connection, SqliteTransaction? transaction, Guid deckId, CancellationToken cancellationToken) =>
        (await connection.QueryAsync<(string Name, string Head, string? WorkingCopy)>(new CommandDefinition(
            """
            SELECT DeckBranches.BranchName, HeadCommitId, SnapshotJson
            FROM DeckBranches
            LEFT JOIN DeckBranchDrafts ON DeckBranchDrafts.DeckId = DeckBranches.DeckId AND DeckBranchDrafts.BranchName = DeckBranches.BranchName
            WHERE DeckBranches.DeckId = @DeckId
            """,
            new { DeckId = Key(deckId) }, transaction, cancellationToken: cancellationToken)))
        .Select(row => new DeckBranchHead(row.Name, row.Head, row.WorkingCopy is null ? null : DeckSnapshotJson.Deserialize(row.WorkingCopy)))
        .ToArray();

    private static async Task<string> CurrentBranchAsync(SqliteConnection connection, SqliteTransaction? transaction, Guid deckId, CancellationToken cancellationToken) =>
        (await connection.ExecuteScalarAsync<string>(new CommandDefinition(
            $"SELECT {CurrentBranch}", new { DeckId = Key(deckId) }, transaction, cancellationToken: cancellationToken)))!;

    private static Task SetHeadAsync(SqliteConnection connection, SqliteTransaction transaction, Guid deckId, string branch, string commitId, CancellationToken cancellationToken) =>
        connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO DeckBranches (DeckId, BranchName, HeadCommitId) VALUES (@DeckId, @Branch, @Head)
            ON CONFLICT (DeckId, BranchName) DO UPDATE SET HeadCommitId = excluded.HeadCommitId
            """,
            new { DeckId = Key(deckId), Branch = branch, Head = commitId },
            transaction,
            cancellationToken: cancellationToken));

    /// \brief The history of the current branch: HEAD, then each parent in turn.
    private static async Task<IReadOnlyList<DeckCommit>> ChainAsync(SqliteConnection connection, SqliteTransaction? transaction, Guid deckId, CancellationToken cancellationToken)
    {
        var rows = (await connection.QueryAsync<CommitRow>(new CommandDefinition(
            SelectCommit + " WHERE DeckId = @DeckId", new { DeckId = Key(deckId) }, transaction, cancellationToken: cancellationToken)))
            .ToDictionary(row => row.CommitId, StringComparer.Ordinal);
        var head = await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
            $"SELECT HeadCommitId FROM DeckBranches WHERE DeckId = @DeckId AND BranchName = {CurrentBranch}",
            new { DeckId = Key(deckId) },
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
        DeckSnapshotJson.Deserialize(row.SnapshotJson),
        row.MergeParentId);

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
        public string? MergeParentId { get; set; }
    }
}
