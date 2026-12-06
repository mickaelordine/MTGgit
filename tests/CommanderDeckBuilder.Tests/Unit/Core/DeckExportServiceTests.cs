using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Decks export to Moxfield (printings, tags, sections) and plain text, and Moxfield imports back (#7).
public sealed class DeckExportServiceTests
{
    private static readonly string NewLine = Environment.NewLine;
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");
    private static readonly CardSearchResult Mountain = Cards.Card("Mountain", "", "Basic Land — Mountain");
    private static readonly CardSearchResult Bolt = Cards.Card("Lightning Bolt", "R", "Instant");
    private static readonly CardSearchResult Guide = Cards.Card("Goblin Guide", "R", "Creature — Goblin Scout");

    [Fact]
    public async Task TheMoxfieldExportHasSectionsPrintingsAndTags()
    {
        var world = new World();
        var deck = await world.DeckAsync();

        var text = await new DeckExportService(world.Printings).ToMoxfieldAsync(deck);

        Assert.Equal(string.Join(NewLine,
            "COMMANDER:",
            "1 Krenko, Mob Boss (M13) 141",
            "",
            "DECK:",
            "30 Mountain (UST) 215",
            "1 Sol Ring (CMM) 214 #!staple #ramp",
            "",
            "SIDEBOARD:",
            "1 Lightning Bolt (LEA) 161",
            "",
            "CONSIDERING:",
            "1 Goblin Guide (ZEN) 126 #aggro"), text);
    }

    [Fact]
    public async Task ACardWhosePrintingIsUnknownIsExportedByName()
    {
        var world = new World();
        var deck = await world.DeckAsync();
        world.Printings.Printings.Remove(Guid.Parse(SolRing.OracleId));

        var text = await new DeckExportService(world.Printings).ToMoxfieldAsync(deck);

        Assert.Contains("1 Sol Ring #!staple #ramp", text.Split(NewLine));
    }

    [Fact]
    public async Task ACommanderWithoutAPrintingIsStillInTheMoxfieldCommanderSection()
    {
        var deck = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));

        var text = await new DeckExportService(new FakePrintingService()).ToMoxfieldAsync(deck);

        Assert.Equal("COMMANDER:" + NewLine + "1 Krenko, Mob Boss", text);
    }

    [Fact]
    public async Task ThePlainTextExportListsCommandersThenTheMainboardByNameWithTotals()
    {
        var world = new World();
        var deck = await world.DeckAsync();
        var otherMountain = world.Add(Mountain, "LEA", "290", new DateOnly(1993, 8, 5));
        deck.AddCard(Mountain.OracleId, otherMountain, DeckZone.Mainboard, oracleCard: new OracleCard("Mountain", Mountain.TypeLine, ColorIdentity.Parse("")));

        var text = new DeckExportService(world.Printings).ToPlainText(deck);

        Assert.Equal(string.Join(NewLine, "1 Krenko, Mob Boss", "31 Mountain", "1 Sol Ring"), text);
    }

    [Fact]
    public async Task AMoxfieldExportImportsBackIntoTheSameDeck()
    {
        var world = new World();
        var deck = await world.DeckAsync();
        var text = await new DeckExportService(world.Printings).ToMoxfieldAsync(deck);

        var result = await new DeckImportService(world.Catalog).ImportAsync(text);

        Assert.Empty(result.Problems);
        Assert.Equal(Describe(deck), Describe(result.Deck!));
    }

    private static string[] Describe(Deck deck) =>
        deck.Entries
            .Select(entry => $"{entry.CardName}|{entry.Zone}|{entry.Quantity}|{entry.SelectedPrintingScryfallId}|{string.Join(",", entry.Tags.Order(StringComparer.Ordinal))}")
            .Order(StringComparer.Ordinal)
            .ToArray();

    /// \brief The same printings known to the import catalog and to the printing service.
    private sealed class World
    {
        public FakeDeckCardCatalog Catalog { get; } = new();

        public FakePrintingService Printings { get; } = new();

        public string Add(CardSearchResult card, string set, string number, DateOnly released)
        {
            Catalog.AddPrinting(card, set, number, released);
            return Printings.Add(card, set, number, released).ScryfallId.ToString("D");
        }

        public async Task<Deck> DeckAsync()
        {
            Add(Cards.Krenko, "M13", "141", new DateOnly(2012, 7, 13));
            Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));
            Add(Mountain, "UST", "215", new DateOnly(2017, 12, 8));
            Add(Bolt, "LEA", "161", new DateOnly(1993, 8, 5));
            Add(Guide, "ZEN", "126", new DateOnly(2009, 10, 2));
            var result = await new DeckImportService(Catalog).ImportAsync("""
                Commander:
                1 Krenko, Mob Boss
                Deck:
                1 Sol Ring #ramp #!staple
                30 Mountain
                Sideboard:
                1 Lightning Bolt
                Considering:
                1 Goblin Guide #aggro
                """);
            return result.Deck!;
        }
    }
}
