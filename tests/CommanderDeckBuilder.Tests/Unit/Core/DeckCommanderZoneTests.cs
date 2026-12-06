using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief The Commander is a card of the deck (Commander zone): listed with the others, never part of the 99.
public sealed class DeckCommanderZoneTests
{
    private const string KrenkoOracle = "oracle-krenko";
    private const string KrenkoPrinting = "printing-krenko";
    private static readonly OracleCard KrenkoCard = new("Krenko, Mob Boss", "Legendary Creature — Goblin Warrior", ColorIdentity.Parse("R"));

    [Fact]
    public void TheCommanderCannotBeAddedToThe99()
    {
        var deck = KrenkoDeck();

        var error = Assert.Throws<InvalidOperationException>(() =>
            deck.AddCard(KrenkoOracle, "printing-other", DeckZone.Mainboard, oracleCard: KrenkoCard));

        Assert.Equal("Krenko, Mob Boss is the Commander: it cannot be added to the 99.", error.Message);
        Assert.Single(deck.Entries);
    }

    [Fact]
    public void TheCommanderIsRecognizedByNameEvenWithoutItsCommanderCard()
    {
        var deck = Deck.Create(new DeckCommander(KrenkoCard.Name, KrenkoCard.ColorIdentity));

        Assert.Throws<InvalidOperationException>(() =>
            deck.AddCard(KrenkoOracle, KrenkoPrinting, DeckZone.Sideboard, oracleCard: KrenkoCard));
        Assert.True(deck.IsCommanderCard("any-oracle", "Krenko, Mob Boss"));
        Assert.False(deck.IsCommanderCard("oracle-sol", "Sol Ring"));
    }

    [Fact]
    public void TheCommanderCardStaysInTheCommanderZoneWithOneCopy()
    {
        var deck = KrenkoDeck();
        deck.MarkAsClean();
        const string message = "Krenko, Mob Boss is the Commander: it stays in the Commander zone.";

        Assert.Equal(message, Assert.Throws<InvalidOperationException>(() => deck.MoveCard(KrenkoPrinting, DeckZone.Mainboard)).Message);
        Assert.Equal(message, Assert.Throws<InvalidOperationException>(() => deck.IncrementCard(KrenkoPrinting)).Message);
        Assert.Equal(message, Assert.Throws<InvalidOperationException>(() => deck.DecrementCard(KrenkoPrinting)).Message);
        Assert.Equal(message, Assert.Throws<InvalidOperationException>(() => deck.RemoveCard(KrenkoPrinting)).Message);
        var entry = Assert.Single(deck.Entries);
        Assert.Equal((DeckZone.Commander, 1), (entry.Zone, entry.Quantity));
        Assert.False(deck.IsDirty);
    }

    [Fact]
    public void AnotherCardCannotBeMovedIntoTheCommanderZone()
    {
        var deck = KrenkoDeck();
        deck.AddCard("oracle-sol", "printing-sol", DeckZone.Mainboard, oracleCard: new OracleCard("Sol Ring", "Artifact", ColorIdentity.Parse("C")));

        var error = Assert.Throws<InvalidOperationException>(() => deck.MoveCard("printing-sol", DeckZone.Commander));

        Assert.Equal("Only the deck's Commanders go in the Commander zone.", error.Message);
    }

    [Fact]
    public void TheCommanderCardKeepsPrintingChangesAndTags()
    {
        var deck = KrenkoDeck();

        deck.ChangePrinting(KrenkoPrinting, "printing-krenko-2");
        deck.AddTag("printing-krenko-2", "#Goblins");

        var entry = Assert.Single(deck.Entries);
        Assert.Equal(("printing-krenko-2", DeckZone.Commander), (entry.SelectedPrintingScryfallId, entry.Zone));
        Assert.Equal(["#goblins"], entry.Tags);
    }

    [Fact]
    public void TheCommanderGroupComesFirstInBothGroupingModes()
    {
        var deck = KrenkoDeck();
        deck.AddCard("oracle-bear", "printing-bear", DeckZone.Mainboard, oracleCard: new OracleCard("Bear", "Creature", ColorIdentity.Parse("C")));

        Assert.Equal(["Commander", "Creature"], new DeckViewProjection().GetGroups(deck, tagsEnabled: false).Select(group => group.Name));
        Assert.Equal(["Commander", "Untagged: Creature"], new DeckViewProjection().GetGroups(deck, tagsEnabled: true).Select(group => group.Name));
    }

    [Fact]
    public void OnlyACommanderCardCanBeAddedToTheCommanderZoneAndOnlyOnce()
    {
        var deck = KrenkoDeck();
        deck.MarkAsClean();

        var other = Assert.Throws<InvalidOperationException>(() => deck.AddCard(
            "oracle-bear", "printing-bear", DeckZone.Commander, oracleCard: new OracleCard("Bear", "Creature", ColorIdentity.Parse("C"))));
        var twice = Assert.Throws<InvalidOperationException>(() => deck.AddCard(KrenkoOracle, KrenkoPrinting, DeckZone.Commander, oracleCard: KrenkoCard));

        Assert.Equal("Only the deck's Commanders go in the Commander zone.", other.Message);
        Assert.Equal("Krenko, Mob Boss is the Commander: it stays in the Commander zone.", twice.Message);
        Assert.Equal(1, Assert.Single(deck.Entries).Quantity);
        Assert.False(deck.IsDirty);
    }

    private static Deck KrenkoDeck()
    {
        var deck = Deck.Create(new DeckCommander(KrenkoCard.Name, KrenkoCard.ColorIdentity));
        deck.AddCard(KrenkoOracle, KrenkoPrinting, DeckZone.Commander, oracleCard: KrenkoCard);
        return deck;
    }
}
