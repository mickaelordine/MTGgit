using CommanderDeckBuilder.Core;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Data;

/// \brief Finds similar cards in the local catalog; the index is built at the first search and again after a catalog sync.
public sealed class CardSimilarityService : ICardSimilarityService
{
    private const string CardsSql = """
        SELECT OracleCards.OracleId, Name, NormalizedName, ColorIdentity, TypeLine, OracleText, CommanderLegality,
               Cmc AS ManaValue, Commanders.OracleId AS CommanderOracleId
        FROM OracleCards
        LEFT JOIN Commanders ON Commanders.OracleId = OracleCards.OracleId
        ORDER BY OracleCards.OracleId
        """;

    private const string CatalogVersionSql = "SELECT DatasetName || '=' || UpdatedAt FROM SyncMetadata ORDER BY DatasetName";

    private readonly LocalStoragePaths _paths;
    private readonly SemaphoreSlim _building = new(1, 1);
    private (string Version, CardSimilarityIndex Index)? _built;

    /// \brief Creates the service.
    /// \param paths The local storage paths.
    public CardSimilarityService(LocalStoragePaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = paths;
    }

    /// <inheritdoc />
    public Task<SimilarCards?> FindSimilarAsync(SimilarCardsRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        // Reading the whole catalog and comparing the texts must not run on the UI thread.
        return Task.Run(async () => (await GetIndexAsync(cancellationToken)).Find(request), cancellationToken);
    }

    private async Task<CardSimilarityIndex> GetIndexAsync(CancellationToken cancellationToken)
    {
        await _building.WaitAsync(cancellationToken);
        try
        {
            await using var connection = new SqliteConnection(_paths.ConnectionString);
            await connection.OpenAsync(cancellationToken);
            var version = string.Join(';', await connection.QueryAsync<string>(new CommandDefinition(CatalogVersionSql, cancellationToken: cancellationToken)));
            if (_built is { } built && built.Version == version)
            {
                return built.Index;
            }

            var rows = await connection.QueryAsync<CardRow>(new CommandDefinition(CardsSql, cancellationToken: cancellationToken));
            var index = new CardSimilarityIndex(rows.Select(row => new CardSearchCandidate(
                row.OracleId,
                row.Name,
                row.ColorIdentity,
                row.CommanderOracleId is not null,
                row.NormalizedName,
                row.TypeLine,
                row.OracleText,
                row.CommanderLegality,
                (decimal)row.ManaValue)));
            _built = (version, index);
            return index;
        }
        finally
        {
            _building.Release();
        }
    }

    private sealed record CardRow(
        string OracleId,
        string Name,
        string NormalizedName,
        string ColorIdentity,
        string TypeLine,
        string? OracleText,
        string? CommanderLegality,
        double ManaValue,
        string? CommanderOracleId);
}
