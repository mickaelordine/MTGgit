using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief The hidden gems picked by the maintainer, grouped by category (round 9, R8).
public sealed class HiddenGemCollectionTests
{
    [Fact]
    public void CategoriesKeepTheDeclaredOrderAndHoldTheirGems()
    {
        var gems = new HiddenGemCollection(
            ["Win condition", "Card draw", "Drain"],
            [
                new HiddenGem("Sanguine Bond", "Drain", "Turns lifegain into a kill."),
                new HiddenGem("Tymna the Weaver", "Card draw", "Draws while attacking."),
                new HiddenGem("Exsanguinate", "Drain", "A big X drain."),
            ]);

        Assert.Equal(["Win condition", "Card draw", "Drain"], gems.Categories.Select(category => category.Name));
        Assert.Empty(gems.Categories[0].Gems);
        Assert.Equal(["Sanguine Bond", "Exsanguinate"], gems.Categories[2].Gems.Select(gem => gem.CardName));
        Assert.Equal(3, gems.Count);
    }

    [Fact]
    public void AGemOfAnUndeclaredCategoryOpensItAfterTheDeclaredOnes()
    {
        var gems = new HiddenGemCollection(
            ["Card draw"],
            [new HiddenGem("Smothering Tithe", "Ramp", "Treasure every turn."), new HiddenGem("Rhystic Study", "card draw", "Tax or draw.")]);

        Assert.Equal(["Card draw", "Ramp"], gems.Categories.Select(category => category.Name));
        Assert.Equal(["Rhystic Study"], gems.Categories[0].Gems.Select(gem => gem.CardName));
    }

    [Fact]
    public void BlankNamesAndCategoriesAreTrimmedOrRefused()
    {
        Assert.Equal(new HiddenGem("Sol Ring", "Ramp", "Note"), new HiddenGem("  Sol Ring ", " Ramp ", " Note "));
        Assert.Throws<ArgumentException>(() => new HiddenGem(" ", "Ramp", ""));
        Assert.Throws<ArgumentException>(() => new HiddenGem("Sol Ring", "", ""));
        Assert.Equal("", new HiddenGem("Sol Ring", "Ramp", null).Note);
    }

    [Fact]
    public void AnEmptyCollectionHasNoGems()
    {
        Assert.Equal(0, HiddenGemCollection.Empty.Count);
        Assert.Empty(HiddenGemCollection.Empty.Categories);
    }
}
