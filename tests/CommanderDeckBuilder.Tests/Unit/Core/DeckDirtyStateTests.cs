using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Every real change of the working deck marks it dirty (the contract the Commit button and #8 consume).
public sealed class DeckDirtyStateTests
{
    [Fact]
    public void AddingACardMarksTheDeckDirty()
    {
        var deck = CleanDeck();

        deck.AddCard("card", "printing-1", DeckZone.Mainboard);

        Assert.True(deck.IsDirty);
    }

    [Fact]
    public void ChangingQuantitiesOrRemovingACardMarksTheDeckDirty()
    {
        var deck = DeckWithCard();
        deck.IncrementCard("printing-1");
        Assert.True(deck.IsDirty);

        deck.MarkAsClean();
        deck.DecrementCard("printing-1");
        Assert.True(deck.IsDirty);

        deck.MarkAsClean();
        deck.RemoveCard("printing-1");
        Assert.True(deck.IsDirty);
    }

    [Fact]
    public void MovingACardToAnotherZoneMarksTheDeckDirtyButStayingDoesNot()
    {
        var deck = DeckWithCard();

        deck.MoveCard("printing-1", DeckZone.Mainboard);
        Assert.False(deck.IsDirty);

        deck.MoveCard("printing-1", DeckZone.Sideboard);
        Assert.True(deck.IsDirty);
    }

    [Fact]
    public void SwitchingToAnotherPrintingMarksTheDeckDirty()
    {
        var deck = DeckWithCard();

        deck.ChangePrinting("printing-1", "printing-2");

        Assert.True(deck.IsDirty);
    }

    [Fact]
    public void ChangingACommanderMarksTheDeckDirtyButReselectingTheSameDoesNot()
    {
        var deck = CleanDeck();

        deck.ChangePrimaryCommander(new DeckCommander("Tymna", ColorIdentity.Parse("W,B")));
        Assert.False(deck.IsDirty);

        deck.ChangeSecondaryCommander(new DeckCommander("Kraum", ColorIdentity.Parse("U,R"), DeckCommanderMechanic.Partner));
        Assert.True(deck.IsDirty);

        deck.MarkAsClean();
        deck.ChangePrimaryCommander(new DeckCommander("Thrasios", ColorIdentity.Parse("G,U")));
        Assert.True(deck.IsDirty);
    }

    private static Deck CleanDeck() => Deck.Create(new DeckCommander("Tymna", ColorIdentity.Parse("W,B")));

    private static Deck DeckWithCard()
    {
        var deck = CleanDeck();
        deck.AddCard("card", "printing-1", DeckZone.Mainboard);
        deck.MarkAsClean();
        return deck;
    }
}
