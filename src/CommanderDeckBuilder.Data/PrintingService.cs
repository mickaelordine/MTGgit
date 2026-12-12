using CommanderDeckBuilder.Core;
using Dapper;
using Microsoft.Data.Sqlite;
using System.Globalization;

namespace CommanderDeckBuilder.Data;

/// <summary>
/// Reads released card printings from the local SQLite catalog.
/// </summary>
public sealed class PrintingService : IPrintingService
{
    private readonly LocalStoragePaths _paths;

    /// <summary>
    /// Creates a printing service using the configured local database.
    /// </summary>
    /// <param name="paths">The local storage paths containing the database.</param>
    public PrintingService(LocalStoragePaths paths)
    {
        _paths = paths;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CardPrinting>> GetPrintingsForCardAsync(Guid oracleId)
    {
        await using var connection = new SqliteConnection(_paths.ConnectionString);
        await connection.OpenAsync();
        var rows = await connection.QueryAsync<PrintingRow>(
            """
            SELECT
                ScryfallId,
                SetCode,
                SetName,
                CollectorNumber,
                ReleasedAt,
                ImageUriNormal,
                ImageUriArtCrop,
                BackImageUriNormal,
                PriceEur,
                PriceUsd
            FROM CardPrintings
            WHERE OracleId = @OracleId
            ORDER BY ReleasedAt DESC, ScryfallId ASC
            """,
            new { OracleId = oracleId.ToString("D") });

        return rows
            .Select(row => new CardPrinting(
                Guid.Parse(row.ScryfallId),
                row.SetCode,
                row.SetName,
                row.CollectorNumber,
                ParseReleasedAt(row.ReleasedAt),
                row.ImageUriNormal,
                row.ImageUriArtCrop,
                PriceOf(row.PriceEur, row.PriceUsd),
                row.BackImageUriNormal))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, CardPrice>> GetPricesAsync(IEnumerable<Guid> scryfallIds)
    {
        ArgumentNullException.ThrowIfNull(scryfallIds);
        var ids = scryfallIds.Distinct().Select(id => id.ToString("D")).ToArray();
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, CardPrice>();
        }

        await using var connection = new SqliteConnection(_paths.ConnectionString);
        await connection.OpenAsync();
        var rows = await connection.QueryAsync<PriceRow>(
            "SELECT ScryfallId, PriceEur, PriceUsd FROM CardPrintings WHERE ScryfallId IN @Ids",
            new { Ids = ids });
        return rows.ToDictionary(row => Guid.Parse(row.ScryfallId), row => PriceOf(row.PriceEur, row.PriceUsd));
    }

    /// \brief Reads the stored prices (invariant decimal text, or null).
    private static CardPrice PriceOf(string? eur, string? usd) => new(Parse(eur), Parse(usd));

    private static decimal? Parse(string? price) =>
        price is null ? null : decimal.Parse(price, NumberStyles.Number, CultureInfo.InvariantCulture);

    /// <inheritdoc />
    public async Task<bool> IsPrintingForCardAsync(Guid oracleId, Guid scryfallId)
    {
        await using var connection = new SqliteConnection(_paths.ConnectionString);
        await connection.OpenAsync();
        var count = await connection.ExecuteScalarAsync<int>(
            """
            SELECT COUNT(*)
            FROM CardPrintings
            WHERE OracleId = @OracleId
              AND ScryfallId = @ScryfallId
            """,
            new
            {
                OracleId = oracleId.ToString("D"),
                ScryfallId = scryfallId.ToString("D")
            });

        return count == 1;
    }

    private static DateOnly? ParseReleasedAt(string? releasedAt)
    {
        if (string.IsNullOrWhiteSpace(releasedAt))
        {
            return null;
        }

        return DateOnly.TryParse(
            releasedAt,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out var parsed)
            ? parsed
            : throw new FormatException(
                $"Card printing ReleasedAt value '{releasedAt}' is not a valid ISO date.");
    }

    private sealed record PrintingRow(
        string ScryfallId,
        string SetCode,
        string SetName,
        string CollectorNumber,
        string? ReleasedAt,
        string? ImageUriNormal,
        string? ImageUriArtCrop,
        string? BackImageUriNormal,
        string? PriceEur,
        string? PriceUsd);

    private sealed record PriceRow(string ScryfallId, string? PriceEur, string? PriceUsd);
}
