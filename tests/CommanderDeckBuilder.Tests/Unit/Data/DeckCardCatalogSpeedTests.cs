using CommanderDeckBuilder.Data;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Tests;

/// \brief Deck-list lookups (import, bulk add) never scan every printing (round 8, R2: ~0.9 s per line on a full catalog).
public sealed class DeckCardCatalogSpeedTests
{
    [Fact]
    public void ANameLookupFiltersTheOracleCardsFirstAndReachesThePrintingsThroughTheirIndex()
    {
        var plan = Plan(SqliteDeckCardCatalog.NameLookupSql, new { Key = "sol ring", FrontFace = "sol ring // %", BackFace = "% // sol ring" });

        Assert.DoesNotContain(plan, step => step.StartsWith("SCAN CardPrintings", StringComparison.Ordinal));
        Assert.Contains(plan, step => step.Contains("CardPrintings USING INDEX IX_CardPrintings_OracleId", StringComparison.Ordinal));
    }

    [Fact]
    public void APrintingLookupUsesTheSetAndCollectorNumberIndex()
    {
        var plan = Plan(SqliteDeckCardCatalog.PrintingLookupSql, new { SetCode = "CMM", CollectorNumber = "214" });

        Assert.DoesNotContain(plan, step => step.StartsWith("SCAN CardPrintings", StringComparison.Ordinal));
        Assert.Contains(plan, step => step.Contains("IX_CardPrintings_SetCollector", StringComparison.Ordinal));
    }

    private static IReadOnlyList<string> Plan(string sql, object arguments)
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        using var connection = new SqliteConnection(fixture.Paths.ConnectionString);
        connection.Open();
        var plan = connection.Query<(long Id, long Parent, long NotUsed, string Detail)>("EXPLAIN QUERY PLAN " + sql, arguments)
            .Select(row => row.Detail)
            .ToArray();
        SqliteConnection.ClearAllPools();
        return plan;
    }
}
