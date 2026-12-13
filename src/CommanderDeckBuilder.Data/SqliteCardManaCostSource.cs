using CommanderDeckBuilder.Core;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Data;

/// \brief Reads the mana costs of cards from the local catalog (`OracleCards.ManaCost`).
public sealed class SqliteCardManaCostSource : ICardManaCostSource
{
    private const string ManaCostsSql = """
        SELECT OracleId, ManaCost
        FROM OracleCards
        WHERE OracleId IN @OracleIds AND ManaCost IS NOT NULL AND ManaCost <> ''
        """;

    private readonly LocalStoragePaths _paths;

    /// \brief Creates the source.
    /// \param paths The local storage paths.
    public SqliteCardManaCostSource(LocalStoragePaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = paths;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, string>> GetManaCostsAsync(IReadOnlyCollection<string> oracleIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(oracleIds);
        if (oracleIds.Count == 0)
        {
            return new Dictionary<string, string>();
        }

        await using var connection = new SqliteConnection(_paths.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<(string OracleId, string ManaCost)>(
            new CommandDefinition(ManaCostsSql, new { OracleIds = oracleIds }, cancellationToken: cancellationToken));
        return rows.ToDictionary(row => row.OracleId, row => row.ManaCost, StringComparer.Ordinal);
    }
}
