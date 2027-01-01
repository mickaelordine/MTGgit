using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Tests;

/// \brief Similar cards read from the local catalog (similar cards, slice 3).
public sealed class CardSimilarityServiceTests
{
    [Fact]
    public async Task TheSimilarCardsComeFromTheCatalog()
    {
        using var fixture = Catalog();
        fixture.InsertCard("o-divination", "Divination", "divination", "U", false, "Sorcery", "Draw two cards.", "legal", 3);

        var similar = await new CardSimilarityService(fixture.Paths).FindSimilarAsync(Request("o-counsel"));

        var card = Assert.Single(similar!.Cards);
        Assert.Equal(new CardSearchResult("o-divination", "Divination", "divination", "U", false, "Sorcery", "Draw two cards.", 3), card.Card);
        Assert.Equal(["Draw"], card.SharedEffects);
    }

    [Fact]
    public async Task ASyncedCatalogIsReadAgainAndAnUnchangedOneIsNot()
    {
        using var fixture = Catalog();
        var service = new CardSimilarityService(fixture.Paths);
        Assert.Empty((await service.FindSimilarAsync(Request("o-counsel")))!.Cards);
        fixture.InsertCard("o-divination", "Divination", "divination", "U", false, "Sorcery", "Draw two cards.", "legal", 3);

        Assert.Empty((await service.FindSimilarAsync(Request("o-counsel")))!.Cards);
        SetSyncDate(fixture, "2026-12-28");

        Assert.Single((await service.FindSimilarAsync(Request("o-counsel")))!.Cards);
    }

    [Fact]
    public async Task TheTagsOfTheCatalogAreComparedToo()
    {
        using var fixture = Catalog();
        using (var connection = new SqliteConnection(fixture.Paths.ConnectionString))
        {
            connection.Execute("""
                INSERT INTO OracleTags (TagNumber, TagId, Slug, ParentIds) VALUES (1, 't', 'evasion', '');
                INSERT INTO CardOracleTags (OracleId, TagNumber) VALUES ('o-counsel', 1), ('o-air', 1);
                """);
        }

        var similar = await new CardSimilarityService(fixture.Paths).FindSimilarAsync(Request("o-counsel"));

        Assert.Equal(["Evasion"], Assert.Single(similar!.Cards).SharedEffects);
    }

    [Fact]
    public async Task ACardTheCatalogDoesNotKnowGivesNothing()
    {
        using var fixture = Catalog();

        Assert.Null(await new CardSimilarityService(fixture.Paths).FindSimilarAsync(Request("o-unknown")));
    }

    private static SimilarCardsRequest Request(string oracleId) => new(oracleId, ColorIdentity.Parse("U"));

    private static SearchStorageFixture Catalog()
    {
        var fixture = new SearchStorageFixture();
        fixture.Initialize();
        fixture.InsertCard("o-counsel", "Counsel of the Soratami", "counsel of the soratami", "U", false, "Sorcery", "Draw two cards.", "legal", 3);
        fixture.InsertCard("o-air", "Air Elemental", "air elemental", "U", false, "Creature — Elemental", "Flying", "legal", 5);
        SetSyncDate(fixture, "2026-12-01");
        return fixture;
    }

    private static void SetSyncDate(SearchStorageFixture fixture, string date)
    {
        using var connection = new SqliteConnection(fixture.Paths.ConnectionString);
        connection.Execute("INSERT OR REPLACE INTO SyncMetadata (DatasetName, UpdatedAt) VALUES ('default_cards', @date)", new { date });
    }
}
