using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Find in deck (Ctrl+F): which card names match and which parts are highlighted (round 11, R2).
public sealed class CardNameFindTests
{
    [Theory]
    [InlineData("Sol Ring", "sol ring", true)]
    [InlineData("Sol Ring", "ring sol", true)]
    [InlineData("Sol Ring", "  RING  ", true)]
    [InlineData("Sol Ring", "sol bolt", false)]
    [InlineData("Nazgûl", "nazgul", true)]
    [InlineData("Sol Ring", "", false)]
    [InlineData("Sol Ring", "   ", false)]
    public void ANameMatchesWhenItHoldsEveryWordOfTheQuery(string name, string query, bool expected)
    {
        Assert.Equal(expected, CardNameFind.Matches(name, query));
    }

    [Fact]
    public void EveryMatchedWordIsHighlightedApart()
    {
        var parts = CardNameFind.Highlight("Sol Ring", "ring so");

        Assert.Equal([("So", true), ("l ", false), ("Ring", true)], parts.Select(part => (part.Text, part.IsMatch)));
    }

    [Fact]
    public void EveryOccurrenceIsHighlightedAndOverlapsMerge()
    {
        var parts = CardNameFind.Highlight("Ring of Rings", "rin ing");

        Assert.Equal([("Ring", true), (" of ", false), ("Ring", true), ("s", false)], parts.Select(part => (part.Text, part.IsMatch)));
    }

    [Fact]
    public void AnAccentedNameKeepsItsOwnLetters()
    {
        var parts = CardNameFind.Highlight("Nazgûl", "GUL");

        Assert.Equal([("Naz", false), ("gûl", true)], parts.Select(part => (part.Text, part.IsMatch)));
    }

    [Fact]
    public void ANameThatDoesNotMatchIsNotHighlighted()
    {
        var parts = CardNameFind.Highlight("Sol Ring", "sol bolt");

        Assert.Equal([("Sol Ring", false)], parts.Select(part => (part.Text, part.IsMatch)));
    }
}
