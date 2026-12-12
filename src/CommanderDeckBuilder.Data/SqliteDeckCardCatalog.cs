using System.Globalization;
using CommanderDeckBuilder.Core;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Data;

/// \brief Finds deck-list cards in the local SQLite catalog (OracleCards + CardPrintings).
public sealed class SqliteDeckCardCatalog : IDeckCardCatalog
{
    private const string Columns = """
        SELECT
            OracleCards.OracleId, OracleCards.Name, OracleCards.NormalizedName, OracleCards.ColorIdentity,
            OracleCards.TypeLine, OracleCards.OracleText, OracleCards.Cmc AS ManaValue,
            EXISTS (SELECT 1 FROM Commanders WHERE Commanders.OracleId = OracleCards.OracleId) AS IsPossibleCommander,
            CardPrintings.ScryfallId, CardPrintings.SetCode, CardPrintings.SetName, CardPrintings.CollectorNumber,
            CardPrintings.ReleasedAt, CardPrintings.ImageUriNormal, CardPrintings.ImageUriArtCrop
        """;

    /// \brief Finds one printing by set code (any case) and collector number, through IX_CardPrintings_SetCollector.
    internal const string PrintingLookupSql = Columns + """

        FROM CardPrintings
        JOIN OracleCards ON OracleCards.OracleId = CardPrintings.OracleId
        WHERE CardPrintings.SetCode = @SetCode COLLATE NOCASE AND CardPrintings.CollectorNumber = @CollectorNumber
        LIMIT 1
        """;

    /// \brief Finds the cheapest printing of a card by name (whole name first, then one face), as CheapestPrinting does:
    ///        euro price, else dollar price, unpriced last, then newest.
    /// \details The names are matched on OracleCards first; CROSS JOIN keeps that order (SQLite never reorders it), so
    ///          only the printings of the matching cards are read, through IX_CardPrintings_OracleId. Left to the
    ///          planner, the query scanned every printing (~0.9 s per line on a full catalog).
    internal const string NameLookupSql = """
        WITH Matches AS (
            SELECT OracleId, NormalizedName = @Key AS IsExact
            FROM OracleCards
            WHERE NormalizedName = @Key
               OR NormalizedName LIKE @FrontFace ESCAPE '\'
               OR NormalizedName LIKE @BackFace ESCAPE '\'
        )
        """ + Columns + """

        FROM Matches
        CROSS JOIN CardPrintings ON CardPrintings.OracleId = Matches.OracleId
        JOIN OracleCards ON OracleCards.OracleId = Matches.OracleId
        ORDER BY Matches.IsExact DESC,
                 COALESCE(CardPrintings.PriceEur, CardPrintings.PriceUsd) IS NULL,
                 CAST(COALESCE(CardPrintings.PriceEur, CardPrintings.PriceUsd) AS REAL),
                 CardPrintings.ReleasedAt DESC, CardPrintings.ScryfallId ASC
        LIMIT 1
        """;

    private readonly LocalStoragePaths _paths;

    /// \brief Creates the catalog.
    /// \param paths The local storage paths.
    public SqliteDeckCardCatalog(LocalStoragePaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = paths;
    }

    /// <inheritdoc />
    public Task<CatalogCard?> FindPrintingAsync(string setCode, string collectorNumber, CancellationToken cancellationToken = default) =>
        QuerySingleAsync(
            PrintingLookupSql,
            new { SetCode = setCode, CollectorNumber = collectorNumber },
            cancellationToken);

    /// <inheritdoc />
    /// \details Same rule as CardNameNormalizer.Names: the whole name, or one face of a two-faced card.
    public Task<CatalogCard?> FindByNameAsync(string name, CancellationToken cancellationToken = default)
    {
        var key = CardNameNormalizer.ToSearchKey(name);
        var escaped = OracleCardSearchRepository.EscapeLikePattern(key);
        return QuerySingleAsync(
            NameLookupSql,
            new { Key = key, FrontFace = escaped + " // %", BackFace = "% // " + escaped },
            cancellationToken);
    }

    private async Task<CatalogCard?> QuerySingleAsync(string sql, object arguments, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_paths.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        var row = await connection.QuerySingleOrDefaultAsync<Row>(new CommandDefinition(sql, arguments, cancellationToken: cancellationToken));
        return row is null ? null : ToCatalogCard(row);
    }

    private static CatalogCard ToCatalogCard(Row row) => new(
        new CardSearchResult(row.OracleId, row.Name, row.NormalizedName, row.ColorIdentity, row.IsPossibleCommander != 0, row.TypeLine, row.OracleText, (decimal)row.ManaValue),
        new CardPrinting(
            Guid.Parse(row.ScryfallId),
            row.SetCode,
            row.SetName,
            row.CollectorNumber,
            DateOnly.TryParse(row.ReleasedAt, CultureInfo.InvariantCulture, out var released) ? released : null,
            row.ImageUriNormal,
            row.ImageUriArtCrop));

    /// \brief The SQLite row shape (Dapper maps by property name).
    private sealed class Row
    {
        public string OracleId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string NormalizedName { get; set; } = string.Empty;
        public string ColorIdentity { get; set; } = string.Empty;
        public string TypeLine { get; set; } = string.Empty;
        public string? OracleText { get; set; }
        public double ManaValue { get; set; }
        public long IsPossibleCommander { get; set; }
        public string ScryfallId { get; set; } = string.Empty;
        public string SetCode { get; set; } = string.Empty;
        public string SetName { get; set; } = string.Empty;
        public string CollectorNumber { get; set; } = string.Empty;
        public string? ReleasedAt { get; set; }
        public string? ImageUriNormal { get; set; }
        public string? ImageUriArtCrop { get; set; }
    }
}
