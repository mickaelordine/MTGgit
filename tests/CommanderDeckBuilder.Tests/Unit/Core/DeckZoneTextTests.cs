using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Bulk edit: a zone written as text; deleted lines and lowered quantities remove cards, new lines and raised
/// quantities add them (round 12, merged with Bulk add in round 17).
public sealed class DeckZoneTextTests
{
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");
    private static readonly CardSearchResult Bolt = Cards.Card("Lightning Bolt", "R", "Instant");
    private static readonly CardSearchResult Mountain = Cards.Card("Mountain", "", "Basic Land — Mountain");
    private static readonly CardSearchResult Nazgul = Cards.Card("Nazgûl", "B", "Creature — Wraith Knight");
    private static readonly CardSearchResult Shock = Cards.Card("Shock", "R", "Instant");

    [Fact]
    public void TheZoneIsWrittenOneLinePerCardByNameWithEveryPrintingSummed()
    {
        var (deck, _) = Setup();

        Assert.Equal(
            string.Join(Environment.NewLine, "1 Lightning Bolt", "7 Mountain", "1 Sol Ring"),
            DeckZoneText.Write(deck, DeckZone.Mainboard));
    }

    [Fact]
    public void OnlyTheCardsOfTheZoneAreWrittenNeverTheCommander()
    {
        var (deck, _) = Setup();

        Assert.Equal("1 Nazgûl", DeckZoneText.Write(deck, DeckZone.Sideboard));
        Assert.DoesNotContain("Krenko", DeckZoneText.Write(deck, DeckZone.Mainboard), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ADeletedLineRemovesTheCardFromTheZone()
    {
        var (deck, importer) = Setup();

        var result = await EditAsync(deck, importer, DeckZone.Mainboard, "1 Lightning Bolt\n7 Mountain");

        Assert.Empty(result.Problems);
        Assert.Equal((0, 1), (result.CardsAdded, result.CardsRemoved));
        Assert.DoesNotContain(deck.Entries, entry => entry.CardName == "Sol Ring");
        Assert.True(deck.IsDirty);
    }

    [Fact]
    public async Task ALoweredQuantityRemovesCopiesFromTheLastPrintingAddedFirst()
    {
        var (deck, importer) = Setup();

        var result = await EditAsync(deck, importer, DeckZone.Mainboard, "1 Lightning Bolt\n3 Mountain\n1 Sol Ring");

        Assert.Equal(4, result.CardsRemoved);
        Assert.Equal([("mountain-1", 3)], Mountains(deck));
    }

    [Fact]
    public async Task ANewLineAddsTheCardInItsCheapestPrinting()
    {
        var (deck, importer) = Setup();

        var result = await EditAsync(deck, importer, DeckZone.Mainboard, DeckZoneText.Write(deck, DeckZone.Mainboard) + "\n2 Shock #burn");

        Assert.Equal((2, 0), (result.CardsAdded, result.CardsRemoved));
        var shock = Assert.Single(deck.Entries, entry => entry.CardName == "Shock");
        Assert.Equal(DeckZone.Mainboard, shock.Zone);
        Assert.Equal(["#burn"], shock.Tags);
        Assert.Equal(2, shock.Quantity);
    }

    [Fact]
    public async Task ACardWrittenAgainGetsOneMoreCopy()
    {
        var (deck, importer) = Setup();

        var result = await EditAsync(deck, importer, DeckZone.Mainboard, DeckZoneText.Write(deck, DeckZone.Mainboard) + "\n1 Sol Ring");

        Assert.Equal((1, 0), (result.CardsAdded, result.CardsRemoved));
        Assert.Equal(2, deck.Entries.Single(entry => entry.CardName == "Sol Ring").Quantity);
    }

    [Fact]
    public async Task ARaisedQuantityAddsTheCopiesToTheLastPrintingAdded()
    {
        var (deck, importer) = Setup();

        var result = await EditAsync(deck, importer, DeckZone.Mainboard, "1 Lightning Bolt\n9 Mountain\n1 Sol Ring");

        Assert.Equal((2, 0), (result.CardsAdded, result.CardsRemoved));
        Assert.Equal([("mountain-1", 3), ("mountain-2", 6)], Mountains(deck));
    }

    [Fact]
    public async Task AnEmptyTextEmptiesTheZoneButLeavesTheOtherZones()
    {
        var (deck, importer) = Setup();

        var result = await EditAsync(deck, importer, DeckZone.Mainboard, string.Empty);

        Assert.Equal(9, result.CardsRemoved);
        Assert.Equal([DeckZone.Commander, DeckZone.Sideboard], deck.Entries.Select(entry => entry.Zone).Order());
    }

    [Fact]
    public async Task AnUnknownCardIsReportedAndNothingChanges()
    {
        var (deck, importer) = Setup();

        var result = await EditAsync(deck, importer, DeckZone.Mainboard, "1 Lightning Bolt\n1 Sol Rng\n1 Shock");

        Assert.Equal((0, 0), (result.CardsAdded, result.CardsRemoved));
        Assert.Equal([(2, "Unknown card: Sol Rng.")], result.Problems.Select(problem => (problem.LineNumber, problem.Message)));
        Assert.Equal(6, deck.Entries.Count);
        Assert.False(deck.IsDirty);
    }

    [Fact]
    public async Task TheCommanderWrittenInTheZoneIsReportedAndNothingChanges()
    {
        var (deck, importer) = Setup();

        var result = await EditAsync(deck, importer, DeckZone.Mainboard, "1 Krenko, Mob Boss");

        Assert.Equal([1], result.Problems.Select(problem => problem.LineNumber));
        Assert.Equal(6, deck.Entries.Count);
    }

    [Fact]
    public async Task AMalformedLineIsReportedAndNothingChanges()
    {
        var (deck, importer) = Setup();

        var result = await EditAsync(deck, importer, DeckZone.Mainboard, "Sol Ring");

        Assert.Equal((0, 0), (result.CardsAdded, result.CardsRemoved));
        Assert.Equal([1], result.Problems.Select(problem => problem.LineNumber));
        Assert.Equal(6, deck.Entries.Count);
    }

    [Fact]
    public async Task BulkEditingTheCommanderZoneIsRefused()
    {
        var (deck, importer) = Setup();

        Assert.Throws<ArgumentException>(() => DeckZoneText.Write(deck, DeckZone.Commander));
        await Assert.ThrowsAsync<ArgumentException>(() => DeckZoneText.ReadAsync(deck, DeckZone.Commander, string.Empty, importer));
    }

    // ---- verification ----

    [Fact]
    public async Task NamesMatchWithoutCaseOrAccentsAndRepeatedLinesAddUp()
    {
        var (deck, importer) = Setup();

        var sideboard = await EditAsync(deck, importer, DeckZone.Sideboard, "1 nazgul");
        var mainboard = await EditAsync(deck, importer, DeckZone.Mainboard, "1 Lightning Bolt\n1 Sol Ring\n4 Mountain\n2 mountain");

        Assert.Equal((0, 0), (sideboard.CardsAdded, sideboard.CardsRemoved));
        Assert.Empty(sideboard.Problems);
        Assert.Equal(1, mainboard.CardsRemoved);
        Assert.Equal([("mountain-1", 3), ("mountain-2", 3)], Mountains(deck));
    }

    [Fact]
    public async Task TheUnchangedTextChangesNothingAndLeavesTheDeckClean()
    {
        var (deck, importer) = Setup();

        var result = await EditAsync(deck, importer, DeckZone.Mainboard, DeckZoneText.Write(deck, DeckZone.Mainboard));

        Assert.Equal((0, 0), (result.CardsAdded, result.CardsRemoved));
        Assert.Empty(result.Problems);
        Assert.False(deck.IsDirty);
    }

    [Fact]
    public async Task ACardOfTheZoneMissingFromTheCatalogCanStillBeKeptOrRemoved()
    {
        var (deck, importer) = Setup();
        deck.AddCard(Cards.OracleIdFor("Old Card"), "old", DeckZone.Mainboard, oracleCard: new OracleCard("Old Card", "Artifact", ColorIdentity.Parse("C")));
        deck.MarkAsClean();

        var result = await EditAsync(deck, importer, DeckZone.Mainboard, "1 Old Card\n1 Lightning Bolt\n7 Mountain");

        Assert.Empty(result.Problems);
        Assert.Equal(1, result.CardsRemoved);
        Assert.Contains(deck.Entries, entry => entry.CardName == "Old Card");
    }

    private static async Task<DeckBulkEditResult> EditAsync(Deck deck, DeckImportService importer, DeckZone zone, string text) =>
        DeckZoneText.Apply(deck, zone, await DeckZoneText.ReadAsync(deck, zone, text, importer));

    private static (string Printing, int Quantity)[] Mountains(Deck deck) =>
        deck.Entries.Where(entry => entry.CardName == "Mountain").Select(entry => (entry.SelectedPrintingScryfallId, entry.Quantity)).ToArray();

    /// \brief Krenko commands; Mainboard: Sol Ring, Lightning Bolt, Mountain ×3 (one printing) + ×4 (another); Sideboard: Nazgûl.
    /// The catalog knows every card but "Old Card", and Shock.
    private static (Deck Deck, DeckImportService Importer) Setup()
    {
        var catalog = new FakeDeckCardCatalog();
        foreach (var card in new[] { Cards.Krenko, SolRing, Bolt, Mountain, Nazgul, Shock })
        {
            catalog.AddPrinting(card, "ABC", "1", new DateOnly(2020, 1, 1));
        }

        var deck = CommanderPairing.CreateDeck(Cards.Krenko, null);
        deck.AddCard(Cards.Krenko.OracleId, "krenko", DeckZone.Commander, oracleCard: OracleCard.From(Cards.Krenko));
        deck.AddCard(SolRing.OracleId, "sol-ring", DeckZone.Mainboard, oracleCard: OracleCard.From(SolRing));
        deck.AddCard(Bolt.OracleId, "bolt", DeckZone.Mainboard, oracleCard: OracleCard.From(Bolt));
        deck.AddCard(Mountain.OracleId, "mountain-1", DeckZone.Mainboard, oracleCard: OracleCard.From(Mountain));
        deck.AddCopies("mountain-1", 2, DeckZone.Mainboard);
        deck.AddCard(Mountain.OracleId, "mountain-2", DeckZone.Mainboard, oracleCard: OracleCard.From(Mountain));
        deck.AddCopies("mountain-2", 3, DeckZone.Mainboard);
        deck.AddCard(Nazgul.OracleId, "nazgul", DeckZone.Sideboard, oracleCard: OracleCard.From(Nazgul));
        deck.MarkAsClean();
        return (deck, new DeckImportService(catalog));
    }
}
