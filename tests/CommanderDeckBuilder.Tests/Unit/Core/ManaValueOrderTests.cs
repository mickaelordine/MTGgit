using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Inside every group the cards go from the lowest mana value to the highest, then by name (round 5, R7).
public sealed class ManaValueOrderTests
{
    [Fact]
    public void EveryGroupListsItsCardsByManaValueThenByName()
    {
        var deck = Deck.Create(new DeckCommander("Omnath", ColorIdentity.Parse("G")));
        deck.AddCard("o-craterhoof", "p-craterhoof", DeckZone.Mainboard, ["#Wincon"], new OracleCard("Craterhoof Behemoth", "Creature", ColorIdentity.Parse("G"), 8));
        deck.AddCard("o-llanowar", "p-llanowar", DeckZone.Mainboard, ["#Ramp"], new OracleCard("Llanowar Elves", "Creature", ColorIdentity.Parse("G"), 1));
        deck.AddCard("o-birds", "p-birds", DeckZone.Mainboard, ["#Ramp"], new OracleCard("Birds of Paradise", "Creature", ColorIdentity.Parse("G"), 1));
        deck.AddCard("o-kodama", "p-kodama", DeckZone.Mainboard, ["#Ramp"], new OracleCard("Kodama's Reach", "Sorcery", ColorIdentity.Parse("G"), 3));

        var byType = new DeckViewProjection().GetGroups(deck, tagsEnabled: false);
        var byTag = new DeckViewProjection().GetGroups(deck, tagsEnabled: true);

        Assert.Equal(["Birds of Paradise", "Llanowar Elves", "Craterhoof Behemoth"], byType.Single(group => group.Name == "Creature").Entries.Select(entry => entry.CardName));
        Assert.Equal(["Birds of Paradise", "Llanowar Elves", "Kodama's Reach"], byTag.Single(group => group.Name == "#ramp").Entries.Select(entry => entry.CardName));
    }

    [Fact]
    public void AnEntryKnowsTheManaValueOfItsCard()
    {
        var entry = new DeckCardEntry("o-bolt", "p-bolt", 1, DeckZone.Mainboard, oracleCard: new OracleCard("Lightning Bolt", "Instant", ColorIdentity.Parse("R"), 1));

        Assert.Equal(1m, entry.ManaValue);
        Assert.Equal(0m, new DeckCardEntry("o-x", "p-x", 1, DeckZone.Mainboard).ManaValue);
    }

    [Fact]
    public void ACatalogCardBringsItsManaValue()
    {
        var card = new CardSearchResult("o-ring", "Sol Ring", "sol ring", "", false, "Artifact", ManaValue: 1);

        Assert.Equal(1m, OracleCard.From(card).ManaValue);
    }

    [Fact]
    public void ARestoredSnapshotKeepsTheManaValue()
    {
        var deck = Deck.Create(new DeckCommander("Omnath", ColorIdentity.Parse("G")));
        deck.AddCard("o-kodama", "p-kodama", DeckZone.Mainboard, oracleCard: new OracleCard("Kodama's Reach", "Sorcery", ColorIdentity.Parse("G"), 3));

        var restored = DeckSnapshot.Of(deck).Entries.Single().ToEntry();

        Assert.Equal(3m, restored.ManaValue);
    }
}
