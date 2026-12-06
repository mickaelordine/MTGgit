using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Rebuilding a stored deck: same content, same pending-changes state, validated again.
public sealed class DeckRestoreTests
{
    private static readonly DeckCommander Krenko = new("Krenko, Mob Boss", ColorIdentity.Parse("R"));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ARestoredDeckKeepsItsPendingChangesStateEvenWithoutCards(bool isDirty)
    {
        var deck = Deck.Restore(Krenko, null, [], isDirty);

        Assert.Equal(isDirty, deck.IsDirty);
        Assert.Empty(deck.Entries);
    }

    [Fact]
    public void ARestoredDeckHasItsEntriesValidatedAgainstItsCommanders()
    {
        var swords = new DeckCardEntry("swords", "printing-1", 3, DeckZone.Mainboard, ["#removal"],
            new OracleCard("Swords to Plowshares", "Instant", ColorIdentity.Parse("W")));

        var deck = Deck.Restore(Krenko, null, [swords], isDirty: false);

        var entry = Assert.Single(deck.Entries);
        Assert.Equal(3, entry.Quantity);
        Assert.True(entry.HasColorIdentityViolation);
        Assert.False(deck.IsDirty);
    }

    [Fact]
    public void TheUnionOfIdentitiesHasEveryColorOfEachOfThem()
    {
        Assert.Equal(
            ColorIdentity.Parse("W,U,B,R"),
            ColorIdentity.Union(ColorIdentity.Parse("W,B"), ColorIdentity.Parse("U,R")));
        Assert.Equal(ColorIdentity.Parse(""), ColorIdentity.Union());
    }
}
