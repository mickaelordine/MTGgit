using CommanderDeckBuilder.Core;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Data;

/// \brief Reads the mana costs of cards (`OracleCards.ManaCost`) and the mana they produce (`CardProducedMana`) from the local catalog.
public sealed class SqliteCardManaCostSource : ICardManaCostSource
{
    private const string ManaCostsSql = """
        SELECT OracleId, ManaCost
        FROM OracleCards
        WHERE OracleId IN @OracleIds AND ManaCost IS NOT NULL AND ManaCost <> ''
        """;

    private const string ProducedManaSql = "SELECT OracleId, Symbols FROM CardProducedMana WHERE OracleId IN @OracleIds";

    private readonly LocalStoragePaths _paths;

    /// \brief Creates the source.
    /// \param paths The local storage paths.
    public SqliteCardManaCostSource(LocalStoragePaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = paths;
    }

    /// <inheritdoc />
    public Task<IReadOnlyDictionary<string, string>> GetManaCostsAsync(IReadOnlyCollection<string> oracleIds, CancellationToken cancellationToken = default) =>
        ReadAsync(ManaCostsSql, oracleIds, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyDictionary<string, string>> GetProducedManaAsync(IReadOnlyCollection<string> oracleIds, CancellationToken cancellationToken = default) =>
        ReadAsync(ProducedManaSql, oracleIds, cancellationToken);

    /// \brief Runs a query giving one text per card.
    private async Task<IReadOnlyDictionary<string, string>> ReadAsync(string sql, IReadOnlyCollection<string> oracleIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(oracleIds);
        if (oracleIds.Count == 0)
        {
            return new Dictionary<string, string>();
        }

        await using var connection = new SqliteConnection(_paths.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<(string OracleId, string Value)>(
            new CommandDefinition(sql, new { OracleIds = oracleIds }, cancellationToken: cancellationToken));
        return rows.ToDictionary(row => row.OracleId, row => row.Value, StringComparer.Ordinal);
    }
}
