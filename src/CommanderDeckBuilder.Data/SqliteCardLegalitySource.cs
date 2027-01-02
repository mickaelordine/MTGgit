using CommanderDeckBuilder.Core;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Data;

/// \brief Reads the Commander legality of cards (`OracleCards.CommanderLegality`) from the local catalog.
public sealed class SqliteCardLegalitySource : ICardLegalitySource
{
    private readonly LocalStoragePaths _paths;

    /// \brief Creates the source.
    /// \param paths The local storage paths.
    public SqliteCardLegalitySource(LocalStoragePaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = paths;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, CardBan>> GetBansAsync(IReadOnlyCollection<string> oracleIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(oracleIds);
        await using var connection = new SqliteConnection(_paths.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<(string OracleId, string Legality)>(new CommandDefinition(
            """
            SELECT OracleId, CommanderLegality
            FROM OracleCards
            WHERE OracleId IN @OracleIds AND CommanderLegality IN ('banned', 'not_legal')
            """,
            new { OracleIds = oracleIds },
            cancellationToken: cancellationToken));
        return rows.ToDictionary(row => row.OracleId, row => row.Legality == "banned" ? CardBan.Banned : CardBan.NotLegal, StringComparer.Ordinal);
    }
}
