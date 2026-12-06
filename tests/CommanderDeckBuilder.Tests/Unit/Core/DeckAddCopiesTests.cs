using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

public sealed class DeckAddCopiesTests
{
    private static readonly OracleCard Forest = new("Forest", "Basic Land — Forest", ColorIdentity.Parse("C"));

    [Fact]
    public void SeveralCopiesAreAddedAtOnce()
    {
        var deck = Deck.Create(new DeckCommander("Omnath", ColorIdentity.Parse("G")));
        deck.AddCard("oracle-forest", "printing-forest", DeckZone.Mainboard, oracleCard: Forest);
        deck.MarkAsClean();

        deck.AddCopies("printing-forest", 9);

        Assert.Equal(10, Assert.Single(deck.Entries).Quantity);
        Assert.True(deck.IsDirty);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void AtLeastOneCopyIsAdded(int count)
    {
        var deck = Deck.Create(new DeckCommander("Omnath", ColorIdentity.Parse("G")));
        deck.AddCard("oracle-forest", "printing-forest", DeckZone.Mainboard, oracleCard: Forest);

        Assert.Throws<ArgumentOutOfRangeException>(() => deck.AddCopies("printing-forest", count));
    }

    [Fact]
    public void TheCommanderGetsNoExtraCopies()
    {
        var deck = Deck.Create(new DeckCommander("Omnath", ColorIdentity.Parse("G")));
        deck.AddCard("oracle-omnath", "printing-omnath", DeckZone.Commander, oracleCard: new OracleCard("Omnath", "Legendary Creature", ColorIdentity.Parse("G")));

        Assert.Throws<InvalidOperationException>(() => deck.AddCopies("printing-omnath", 2));
    }
}
