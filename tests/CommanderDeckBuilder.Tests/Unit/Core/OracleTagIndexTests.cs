using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Scryfall's community tags of a card and the wider tags they belong to (ScryLens, slice 2).
public sealed class OracleTagIndexTests
{
    private static readonly OracleTag[] Tags =
    [
        new("1", "removal", []), new("2", "removal-creature", ["1"]), new("3", "removal-destroy", ["1"]), new("4", "murder", ["2", "3"]),
        new("5", "cycle", []), new("6", "cycle-dmu-common", ["5"]), new("7", "some-lore", ["6"]),
        new("8", "triggered-ability", []), new("9", "jace-character", []), new("10", "loop-a", ["11"]), new("11", "loop-b", ["10"]),
    ];

    [Fact]
    public void ACardHasItsOwnTagsAndEveryWiderTagOnce()
    {
        var index = new OracleTagIndex(Tags, [("card", "4")]);

        Assert.Equal(["murder"], index.TagsOf("card"));
        Assert.Equal(["murder", "removal", "removal-creature", "removal-destroy"], index.TagsAndAncestorsOf("card").Order());
    }

    [Theory]
    [InlineData("5")] // a cycle of cards
    [InlineData("6")]
    [InlineData("7")] // whatever is below a cycle
    [InlineData("8")] // says nothing about what the card does
    [InlineData("9")]
    public void TagsThatDoNotTellWhatTheCardDoesAreLeftOut(string tag)
    {
        var index = new OracleTagIndex(Tags, [("card", tag), ("card", "2")]);

        Assert.Equal(["removal-creature"], index.TagsOf("card"));
    }

    [Fact]
    public void AnUnknownCardOrTagGivesNothingAndALoopEnds()
    {
        var index = new OracleTagIndex(Tags, [("card", "404"), ("loop", "10")]);

        Assert.Empty(index.TagsOf("card"));
        Assert.Empty(index.TagsAndAncestorsOf("nobody"));
        Assert.Equal(["loop-a", "loop-b"], index.TagsAndAncestorsOf("loop").Order());
    }
}
