using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;

namespace CommanderDeckBuilder.Tests;

/// \brief The hidden gems are a JSON file shipped inside the app (round 9, R8).
public sealed class HiddenGemSourceTests
{
    [Fact]
    public void TheJsonListIsReadWithItsCategoriesAndNotes()
    {
        var gems = HiddenGemJson.Parse(
            """
            {
              "categories": ["Win condition", "Drain"],
              "gems": [
                { "card": "Sanguine Bond", "category": "Drain", "why": "Turns lifegain into a kill." },
                { "card": "Approach of the Second Sun", "category": "Win condition" }
              ]
            }
            """);

        Assert.Equal(["Win condition", "Drain"], gems.Categories.Select(category => category.Name));
        Assert.Equal(new HiddenGem("Sanguine Bond", "Drain", "Turns lifegain into a kill."), gems.Categories[1].Gems.Single());
        Assert.Equal("", gems.Categories[0].Gems.Single().Note);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{ "gems": [ { "category": "Drain" } ] }""")]
    [InlineData("""{ "gems": [ { "card": "Sol Ring" } ] }""")]
    public void AMalformedListIsRefusedWithAReadableMessage(string json)
    {
        var refused = Assert.Throws<FormatException>(() => HiddenGemJson.Parse(json));

        Assert.StartsWith("The hidden gems list is not valid", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheShippedListLoadsWithTheMaintainersCategories()
    {
        var gems = await new EmbeddedHiddenGemSource().LoadAsync();

        Assert.Equal(
            ["Win condition", "Card draw", "Targeted removal", "Drain"],
            gems.Categories.Take(4).Select(category => category.Name));
    }

    [Fact]
    public void TheShippedListIsAFileOfTheRepository()
    {
        Assert.True(System.IO.File.Exists(XamlFiles.Path("src/CommanderDeckBuilder.Data/HiddenGems/hidden-gems.json")));
    }
}
