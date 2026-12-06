using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief A pasted list becomes a deck: Commanders, zones, printings and tags, with a problem summary (#7).
public sealed class DeckImportServiceTests
{
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");
    private static readonly CardSearchResult Bolt = Cards.Card("Lightning Bolt", "R", "Instant");
    private static readonly CardSearchResult Mountain = Cards.Card("Mountain", "", "Basic Land — Mountain");
    private static readonly CardSearchResult Guide = Cards.Card("Goblin Guide", "R", "Creature — Goblin Scout");
    private static readonly CardSearchResult Counterspell = Cards.Card("Counterspell", "U", "Instant");

    [Fact]
    public async Task AMoxfieldListFillsEveryZoneWithItsPrintingsAndTags()
    {
        var catalog = Catalog();

        var result = await new DeckImportService(catalog).ImportAsync("""
            Commander:
            1 Krenko, Mob Boss (M13) 141
            Deck:
            1 Sol Ring (CMM) 214 *F* #ramp #!staple
            30 Mountain
            Sideboard:
            1 Lightning Bolt
            Considering:
            1 Goblin Guide #aggro
            """);

        var deck = Assert.IsType<Deck>(result.Deck);
        Assert.Empty(result.Problems);
        Assert.Equal("Krenko, Mob Boss", deck.PrimaryCommander.Name);
        Assert.Null(deck.SecondaryCommander);
        Assert.Equal(
            [("Krenko, Mob Boss", DeckZone.Commander, 1, catalog.PrintingId(Cards.Krenko, "M13")),
             ("Sol Ring", DeckZone.Mainboard, 1, catalog.PrintingId(SolRing, "CMM")),
             ("Mountain", DeckZone.Mainboard, 30, catalog.PrintingId(Mountain, "UST")),
             ("Lightning Bolt", DeckZone.Sideboard, 1, catalog.PrintingId(Bolt, "LEA")),
             ("Goblin Guide", DeckZone.Considering, 1, catalog.PrintingId(Guide, "ZEN"))],
            deck.Entries.Select(entry => (entry.CardName, entry.Zone, entry.Quantity, entry.SelectedPrintingScryfallId)));
        Assert.Equal(["#!staple", "#ramp"], deck.Entries.Single(entry => entry.CardName == "Sol Ring").Tags.Order(StringComparer.Ordinal));
        Assert.Equal(["#aggro"], deck.Entries.Single(entry => entry.CardName == "Goblin Guide").Tags);
        Assert.False(deck.IsDirty);
    }

    [Fact]
    public async Task TheSamePrintingInTwoSectionsGivesTwoEntriesFlaggedOverTheCopyLimit()
    {
        var catalog = Catalog();

        var result = await new DeckImportService(catalog).ImportAsync("""
            Commander:
            1 Krenko, Mob Boss
            Deck:
            1 Sol Ring (CMM) 214
            Sideboard:
            2 Sol Ring (CMM) 214
            """);

        var deck = Assert.IsType<Deck>(result.Deck);
        Assert.Empty(result.Problems);
        var rings = deck.Entries.Where(entry => entry.CardName == "Sol Ring").OrderBy(entry => entry.Zone).ToArray();
        Assert.Equal([(DeckZone.Mainboard, 1), (DeckZone.Sideboard, 2)], rings.Select(entry => (entry.Zone, entry.Quantity)));
        Assert.All(rings, entry => Assert.True(entry.HasCopyLimitViolation));
    }

    [Fact]
    public async Task AnUnknownPrintingFallsBackToTheLatestPrintingOfTheName()
    {
        var catalog = Catalog();
        catalog.AddPrinting(SolRing, "LEA", "270", new DateOnly(1993, 8, 5));

        var result = await new DeckImportService(catalog).ImportAsync("1 Krenko, Mob Boss\n1 Sol Ring (XXX) 999");

        Assert.Equal(catalog.PrintingId(SolRing, "CMM"), result.Deck!.Entries.Single(entry => entry.CardName == "Sol Ring").SelectedPrintingScryfallId);
        Assert.Empty(result.Problems);
    }

    [Fact]
    public async Task APrintingOfAnotherCardIsNotTrusted()
    {
        var catalog = Catalog();

        var result = await new DeckImportService(catalog).ImportAsync("1 Krenko, Mob Boss\n1 Sol Ring (M13) 141");

        Assert.Equal(catalog.PrintingId(SolRing, "CMM"), result.Deck!.Entries.Single(entry => entry.CardName == "Sol Ring").SelectedPrintingScryfallId);
    }

    [Fact]
    public async Task WithoutHeadersTheFirstLineIsTheCommanderAndTheRestIsTheMainboard()
    {
        var result = await new DeckImportService(Catalog()).ImportAsync("1 Krenko, Mob Boss\n1 Sol Ring\n2x Mountain");

        var deck = result.Deck!;
        Assert.Equal("Krenko, Mob Boss", deck.PrimaryCommander.Name);
        Assert.Equal(
            [("Krenko, Mob Boss", DeckZone.Commander), ("Sol Ring", DeckZone.Mainboard), ("Mountain", DeckZone.Mainboard)],
            deck.Entries.Select(entry => (entry.CardName, entry.Zone)));
    }

    [Fact]
    public async Task ASecondLineThatPairsWithTheFirstIsTheSecondCommander()
    {
        var result = await new DeckImportService(Catalog()).ImportAsync("1 Tymna the Weaver\n1 Kraum, Ludevic's Opus\n1 Sol Ring");

        var deck = result.Deck!;
        Assert.Equal(("Tymna the Weaver", "Kraum, Ludevic's Opus"), (deck.PrimaryCommander.Name, deck.SecondaryCommander?.Name));
        Assert.Equal(DeckCommanderMechanic.Partner, deck.SecondaryCommander!.Mechanic);
        Assert.Equal(2, deck.Entries.Count(entry => entry.Zone == DeckZone.Commander));
    }

    [Fact]
    public async Task ASecondLineThatDoesNotPairIsAMainboardCard()
    {
        var result = await new DeckImportService(Catalog()).ImportAsync("1 Krenko, Mob Boss\n1 Kraum, Ludevic's Opus");

        Assert.Null(result.Deck!.SecondaryCommander);
        Assert.Equal(DeckZone.Mainboard, result.Deck.Entries.Single(entry => entry.CardName == "Kraum, Ludevic's Opus").Zone);
    }

    [Fact]
    public async Task OffColorCardsAreImportedWithTheRedDot()
    {
        var result = await new DeckImportService(Catalog()).ImportAsync("1 Krenko, Mob Boss\n1 Counterspell");

        Assert.True(result.Deck!.Entries.Single(entry => entry.CardName == "Counterspell").HasColorIdentityViolation);
    }

    [Fact]
    public async Task UnknownNamesAndMalformedLinesAreReportedAndTheRestIsImported()
    {
        var result = await new DeckImportService(Catalog()).ImportAsync("1 Krenko, Mob Boss\n1 Bananas\nhello\n1 Sol Ring");

        Assert.Equal(["Krenko, Mob Boss", "Sol Ring"], result.Deck!.Entries.Select(entry => entry.CardName));
        Assert.Equal(
            [(2, "Unknown card: Bananas."), (3, "Not a deck list line (expected \"1 Card Name\").")],
            result.Problems.Select(problem => (problem.LineNumber, problem.Message)));
    }

    [Fact]
    public async Task TheCommanderListedAgainAmongTheCardsIsReported()
    {
        var result = await new DeckImportService(Catalog()).ImportAsync("Commander:\n1 Krenko, Mob Boss\nDeck:\n1 Krenko, Mob Boss");

        Assert.Single(result.Deck!.Entries);
        Assert.Equal((4, "Krenko, Mob Boss is the Commander: it cannot be added to the 99."), (result.Problems.Single().LineNumber, result.Problems.Single().Message));
    }

    [Theory]
    [InlineData("1 Bananas\n1 Sol Ring", "Unknown card: Bananas.")]
    [InlineData("Deck:\n1 Sol Ring", "No Commander: write it on the first line or under \"Commander:\".")]
    [InlineData("", "No Commander: write it on the first line or under \"Commander:\".")]
    [InlineData("1 Sol Ring\n1 Mountain", "Sol Ring cannot be a Commander.")]
    public async Task WithoutAValidCommanderNoDeckIsMade(string text, string message)
    {
        var result = await new DeckImportService(Catalog()).ImportAsync(text);

        Assert.Null(result.Deck);
        Assert.Contains(message, result.Problems.Select(problem => problem.Message));
    }

    [Fact]
    public async Task ThreeCommandersAreTooMany()
    {
        var result = await new DeckImportService(Catalog()).ImportAsync("Commander:\n1 Tymna the Weaver\n1 Kraum, Ludevic's Opus\n1 Krenko, Mob Boss");

        Assert.NotNull(result.Deck);
        Assert.Contains((4, "A deck has at most two Commanders: Krenko, Mob Boss was skipped."), result.Problems.Select(problem => (problem.LineNumber, problem.Message)));
    }

    private static FakeDeckCardCatalog Catalog()
    {
        var catalog = new FakeDeckCardCatalog();
        catalog.AddPrinting(Cards.Krenko, "M13", "141", new DateOnly(2012, 7, 13));
        catalog.AddPrinting(Cards.Krenko, "RVR", "125", new DateOnly(2024, 1, 12));
        catalog.AddPrinting(Cards.Tymna, "C16", "48", new DateOnly(2016, 11, 11));
        catalog.AddPrinting(Cards.Kraum, "C16", "38", new DateOnly(2016, 11, 11));
        catalog.AddPrinting(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));
        catalog.AddPrinting(Mountain, "UST", "215", new DateOnly(2017, 12, 8));
        catalog.AddPrinting(Bolt, "LEA", "161", new DateOnly(1993, 8, 5));
        catalog.AddPrinting(Guide, "ZEN", "126", new DateOnly(2009, 10, 2));
        catalog.AddPrinting(Counterspell, "LEA", "54", new DateOnly(1993, 8, 5));
        return catalog;
    }
}

/// \brief In-memory catalog: printings per card, the newest one answers name lookups.
internal sealed class FakeDeckCardCatalog : IDeckCardCatalog
{
    private readonly List<CatalogCard> _printings = [];

    public void AddPrinting(CardSearchResult card, string setCode, string collectorNumber, DateOnly releasedAt) =>
        _printings.Add(new CatalogCard(card, new CardPrinting(
            Cards.GuidFor($"{card.Name}|{setCode}|{collectorNumber}"),
            setCode,
            setCode + " set",
            collectorNumber,
            releasedAt,
            $"https://cards.test/{setCode}/{collectorNumber}.jpg",
            null)));

    public string PrintingId(CardSearchResult card, string setCode) =>
        _printings.Single(found => found.Card == card && found.Printing.SetCode == setCode).Printing.ScryfallId.ToString("D");

    public Task<CatalogCard?> FindPrintingAsync(string setCode, string collectorNumber, CancellationToken cancellationToken = default) =>
        Task.FromResult(_printings.FirstOrDefault(found =>
            found.Printing.SetCode.Equals(setCode, StringComparison.OrdinalIgnoreCase) && found.Printing.CollectorNumber == collectorNumber));

    public Task<CatalogCard?> FindByNameAsync(string name, CancellationToken cancellationToken = default) =>
        Task.FromResult(_printings
            .Where(found => found.Card.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(found => found.Printing.ReleasedAt)
            .FirstOrDefault());
}
