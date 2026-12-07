using CommanderDeckBuilder.Core;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Data;

/// \brief Keeps the tag colors in the local SQLite database (table TagColors, one row per tag).
public sealed class SqliteTagColorStore : ITagColorStore
{
    private readonly LocalStoragePaths _paths;

    /// \brief Creates the store over the configured local database.
    /// \param paths The local storage paths containing the database.
    public SqliteTagColorStore(LocalStoragePaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = paths;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, string>> LoadAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<(string Tag, string Color)>(new CommandDefinition(
            "SELECT Tag, Color FROM TagColors", cancellationToken: cancellationToken));
        return rows.ToDictionary(row => row.Tag, row => row.Color, StringComparer.Ordinal);
    }

    /// <inheritdoc />
    public async Task SaveAsync(string tag, string color, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tag);
        ArgumentException.ThrowIfNullOrWhiteSpace(color);
        await using var connection = await OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "INSERT INTO TagColors (Tag, Color) VALUES (@Tag, @Color) ON CONFLICT (Tag) DO NOTHING",
            new { Tag = tag, Color = color },
            cancellationToken: cancellationToken));
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_paths.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }
}
