using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Bulk add: a pasted plain-text list fills one zone of an existing deck (round 6, R3).
public sealed class DeckBulkAddTests
{
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");
    private static readonly CardSearchResult Bolt = Cards.Card("Lightning Bolt", "R", "Instant");
    private static readonly CardSearchResult Mountain = Cards.Card("Mountain", "", "Basic Land — Mountain");

    [Fact]
    public async Task PastedCardsAreAddedToTheChosenZone()
    {
        var (service, deck) = Setup();

        var result = await AddAsync(service, deck, "1 Sol Ring\n10 Mountain #lands", DeckZone.Sideboard);

        Assert.Equal(11, result.CardsAdded);
        Assert.Empty(result.Problems);
        Assert.Equal([("Sol Ring", 1, DeckZone.Sideboard), ("Mountain", 10, DeckZone.Sideboard)],
            deck.Entries.Where(entry => entry.Zone != DeckZone.Commander).Select(entry => (entry.CardName, entry.Quantity, entry.Zone)));
        Assert.Equal(["#lands"], deck.Entries.Single(entry => entry.CardName == "Mountain").Tags);
        Assert.True(deck.IsDirty);
    }

    [Fact]
    public async Task UnknownCardsAreReportedByLineAndTheOthersAreAdded()
    {
        var (service, deck) = Setup();

        var result = await AddAsync(service, deck, "1 Sol Ring\n1 Bananas", DeckZone.Mainboard);

        Assert.Equal(1, result.CardsAdded);
        Assert.Equal([(2, "Unknown card: Bananas.")], result.Problems.Select(problem => (problem.LineNumber, problem.Message)));
    }

    [Fact]
    public async Task SectionHeadersAreIgnoredEverythingGoesToTheChosenZone()
    {
        var (service, deck) = Setup();

        await AddAsync(service, deck, "Commander:\n1 Lightning Bolt\nSideboard:\n1 Sol Ring", DeckZone.Considering);

        Assert.All(deck.Entries.Where(entry => entry.Zone != DeckZone.Commander), entry => Assert.Equal(DeckZone.Considering, entry.Zone));
        Assert.Equal(2, deck.Entries.Count(entry => entry.Zone == DeckZone.Considering));
    }

    [Fact]
    public async Task BulkAddingToTheCommanderZoneIsRefused()
    {
        var (service, deck) = Setup();

        await Assert.ThrowsAsync<ArgumentException>(() => AddAsync(service, deck, "1 Sol Ring", DeckZone.Commander));
    }

    // ---- verification ----

    [Fact]
    public async Task ACardAlreadyInTheZoneGetsTheCopiesAdded()
    {
        var (service, deck) = Setup();
        await AddAsync(service, deck, "1 Mountain", DeckZone.Mainboard);

        await AddAsync(service, deck, "2 Mountain", DeckZone.Mainboard);

        Assert.Equal(3, deck.Entries.Single(entry => entry.CardName == "Mountain").Quantity);
    }

    [Fact]
    public async Task TheCommanderPastedInTheListIsReportedNotAdded()
    {
        var (service, deck) = Setup();

        var result = await AddAsync(service, deck, "1 Krenko, Mob Boss\n1 Sol Ring", DeckZone.Mainboard);

        Assert.Equal(1, result.CardsAdded);
        Assert.Equal([1], result.Problems.Select(problem => problem.LineNumber));
    }

    private static async Task<DeckBulkAddResult> AddAsync(DeckImportService service, Deck deck, string text, DeckZone zone)
    {
        var resolved = await service.ResolveAsync(text);
        return DeckImportService.AddTo(deck, resolved, zone);
    }

    private static (DeckImportService Service, Deck Deck) Setup()
    {
        var catalog = new FakeDeckCardCatalog();
        catalog.AddPrinting(Cards.Krenko, "M13", "141", new DateOnly(2012, 7, 13));
        catalog.AddPrinting(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));
        catalog.AddPrinting(Mountain, "UST", "215", new DateOnly(2017, 12, 8));
        catalog.AddPrinting(Bolt, "LEA", "161", new DateOnly(1993, 8, 5));
        var deck = CommanderPairing.CreateDeck(Cards.Krenko, null);
        deck.AddCard(Cards.Krenko.OracleId, catalog.PrintingId(Cards.Krenko, "M13"), DeckZone.Commander, oracleCard: OracleCard.From(Cards.Krenko));
        deck.MarkAsClean();
        return (new DeckImportService(catalog), deck);
    }
}
