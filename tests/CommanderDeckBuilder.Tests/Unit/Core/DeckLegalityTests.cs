using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Whether a deck can be played in Commander, and why not.
public sealed class DeckLegalityTests
{
    private static readonly Dictionary<string, CardBan> NoBans = [];

    [Fact]
    public void AHundredLegalCardsAreALegalDeck()
    {
        var legality = DeckLegality.Of(FullDeck(), NoBans);

        Assert.Equal(100, legality.CardCount);
        Assert.True(legality.IsLegal);
    }

    [Fact]
    public void AMissingCardMakesTheDeckNotLegal()
    {
        var deck = FullDeck();
        deck.DecrementCard("p-mountain");

        var legality = DeckLegality.Of(deck, NoBans);

        Assert.Equal((99, false), (legality.CardCount, legality.IsLegal));
    }

    [Fact]
    public void BannedAndNotLegalCardsAreToldApart()
    {
        var deck = FullDeck();
        Add(deck, "lotus", "Black Lotus");
        Add(deck, "acorn", "Acorn Card");

        var legality = DeckLegality.Of(deck, new Dictionary<string, CardBan> { ["lotus"] = CardBan.Banned, ["acorn"] = CardBan.NotLegal });

        Assert.Equal(["Black Lotus"], legality.Banned);
        Assert.Equal(["Acorn Card"], legality.NotLegal);
        Assert.False(legality.IsLegal);
    }

    [Fact]
    public void OffColorCardsAndExtraCopiesAreListedByName()
    {
        var deck = FullDeck();
        Add(deck, "growth", "Giant Growth", "G");
        Add(deck, "ring", "Sol Ring");
        deck.AddCopies("p-ring", 1);

        var legality = DeckLegality.Of(deck, NoBans);

        Assert.Equal(["Giant Growth"], legality.OffColor);
        Assert.Equal(["Sol Ring"], legality.TooManyCopies);
    }

    [Fact]
    public void TheSideboardAndConsideringAreNotPlayed()
    {
        var deck = FullDeck();
        Add(deck, "lotus", "Black Lotus", zone: DeckZone.Sideboard);
        Add(deck, "growth", "Giant Growth", "G", DeckZone.Considering);
        Add(deck, "ring", "Sol Ring", zone: DeckZone.Considering);
        deck.DecrementCard("p-mountain");
        Add(deck, "ring", "Sol Ring");

        Assert.True(DeckLegality.Of(deck, new Dictionary<string, CardBan> { ["lotus"] = CardBan.Banned }).IsLegal);
    }

    private static void Add(Deck deck, string id, string name, string colors = "", DeckZone zone = DeckZone.Mainboard) =>
        deck.AddCard(id, "p-" + id, zone, oracleCard: new OracleCard(name, "Artifact", ColorIdentity.Parse(colors)));

    private static Deck FullDeck()
    {
        var deck = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));
        Add(deck, "krenko", "Krenko, Mob Boss", "R", DeckZone.Commander);
        deck.AddCard("mountain", "p-mountain", DeckZone.Mainboard, oracleCard: new OracleCard("Mountain", "Basic Land — Mountain", ColorIdentity.Parse("R")));
        deck.AddCopies("p-mountain", 98);
        return deck;
    }
}
