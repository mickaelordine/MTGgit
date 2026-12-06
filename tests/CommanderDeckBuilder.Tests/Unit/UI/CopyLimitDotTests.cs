using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief A card beyond its copy limit shows a yellow dot, next to the red color-identity dot.
public sealed class CopyLimitDotTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public async Task ASecondCopyOfASingletonCardIsFlaggedOnTheMainboard()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        var solRing = Cards.Card("Sol Ring", "");
        DeckZonesViewModelTests.Add(harness, solRing);
        DeckZonesViewModelTests.Add(harness, solRing);

        var entry = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single(entry => entry.CardName == "Sol Ring");

        Assert.Equal(2, entry.Quantity);
        Assert.True(entry.HasCopyLimitViolation);
    }

    // The exceptions (basics, "any number" cards, Nazgûl) are Core rules, covered by DeckValidationTests.

    [Fact]
    public void TheCardRowShowsAYellowCopyLimitDot()
    {
        var dot = Dots().Single(ellipse => (string?)ellipse.Attribute("Visibility") is { } visibility && visibility.Contains("HasCopyLimitViolation"));

        Assert.Equal("{DynamicResource WarningBrush}", (string?)dot.Attribute("Fill"));
        Assert.Equal("Exceeds the copy limit", (string?)dot.Attribute("ToolTip"));
    }

    [Theory]
    [InlineData("WarningBrush")]
    [InlineData("ViolationBrush")]
    public void TheDotColorsExistInBothBaseThemes(string key)
    {
        Assert.Contains(key, BaseThemeService.ResourceKeys);
        var theme = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/Themes/BaseTheme.xaml"));
        Assert.Contains(theme.Descendants(), element => element.Attributes().Any(attribute => attribute.Name.LocalName == "Key" && attribute.Value == key));
    }

    private static IEnumerable<XElement> Dots()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));
        var template = view.Descendants(Presentation + "DataTemplate")
            .Single(element => element.Attributes().Any(attribute => attribute.Name.LocalName == "Key" && attribute.Value == "DeckEntryTemplate"));
        return template.Descendants(Presentation + "Ellipse");
    }
}
