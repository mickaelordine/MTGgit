using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief A card beyond its copy limit shows a yellow warning symbol, next to the red color-identity one (round 9, R2).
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
    public void TheCardRowShowsAYellowCopyLimitWarningSymbol()
    {
        var warning = Warnings().Single(text => (string?)text.Attribute("Visibility") is { } visibility && visibility.Contains("HasCopyLimitViolation"));

        Assert.Equal("⚠", (string?)warning.Attribute("Text"));
        Assert.Equal("{DynamicResource WarningBrush}", (string?)warning.Attribute("Foreground"));
        Assert.Equal("Exceeds the copy limit", (string?)warning.Attribute("ToolTip"));
    }

    [Fact]
    public void TheCardRowHasNoViolationDotsAnymore()
    {
        Assert.DoesNotContain(EntryTemplate().Descendants(Presentation + "Ellipse"),
            ellipse => ((string?)ellipse.Attribute("Visibility") ?? "").Contains("Violation", StringComparison.Ordinal));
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

    private static IEnumerable<XElement> Warnings() => EntryTemplate().Descendants(Presentation + "TextBlock");

    private static XElement EntryTemplate()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));
        return view.Descendants(Presentation + "DataTemplate")
            .Single(element => element.Attributes().Any(attribute => attribute.Name.LocalName == "Key" && attribute.Value == "DeckEntryTemplate"));
    }
}
