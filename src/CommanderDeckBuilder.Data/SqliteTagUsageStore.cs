using System.Globalization;
using CommanderDeckBuilder.Core;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Data;

/// \brief Stores tag uses in the local SQLite database (one row per tag and deck: its latest use).
public sealed class SqliteTagUsageStore : ITagUsageStore
{
    private readonly LocalStoragePaths _paths;

    /// \brief Creates the store over the configured local database.
    /// \param paths The local storage paths containing the database.
    public SqliteTagUsageStore(LocalStoragePaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = paths;
    }

    /// <inheritdoc />
    public async Task RecordAsync(TagUsage usage, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(usage);
        await using var connection = await OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO TagUsages (Tag, DeckId, UsedAt) VALUES (@Tag, @DeckId, @UsedAt)
            ON CONFLICT (Tag, DeckId) DO UPDATE SET UsedAt = max(UsedAt, excluded.UsedAt);
            DELETE FROM HiddenTags WHERE Tag = @Tag;
            """,
            new
            {
                usage.Tag,
                DeckId = usage.DeckId.ToString("D"),
                UsedAt = usage.UsedAt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
            },
            cancellationToken: cancellationToken));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TagUsage>> ListAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<UsageRow>(new CommandDefinition(
            "SELECT Tag, DeckId, UsedAt FROM TagUsages",
            cancellationToken: cancellationToken));
        return rows
            .Select(row => new TagUsage(
                row.Tag,
                Guid.Parse(row.DeckId),
                DateTimeOffset.Parse(row.UsedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task HideAsync(string tag, CancellationToken cancellationToken = default)
    {
        var normalized = Tag.Parse(tag).Value;
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            DELETE FROM TagUsages WHERE Tag = @Tag;
            INSERT OR IGNORE INTO HiddenTags (Tag) VALUES (@Tag);
            """,
            new { Tag = normalized },
            transaction,
            cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> ListHiddenAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        var tags = await connection.QueryAsync<string>(new CommandDefinition(
            "SELECT Tag FROM HiddenTags ORDER BY Tag",
            cancellationToken: cancellationToken));
        return tags.ToArray();
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_paths.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    private sealed record UsageRow(string Tag, string DeckId, string UsedAt);
}
