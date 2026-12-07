using System.Xml.Linq;

namespace CommanderDeckBuilder.Tests;

/// \brief Removals look dangerous and "Group by tag" stands out when on (round 8, R1 and R5).
public sealed class Round8StylesTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    [Theory]
    [InlineData("− Remove a copy")]
    [InlineData("✕ Remove from deck")]
    public void RemoveMenuItemsUseTheDangerStyle(string header)
    {
        var item = Builder().Descendants(Presentation + "MenuItem").Single(menu => (string?)menu.Attribute("Header") == header);

        Assert.Equal("{StaticResource DangerMenuItem}", (string?)item.Attribute("Style"));
    }

    [Fact]
    public void TheDangerStyleTurnsTheItemRedWhenHighlighted()
    {
        var style = Style("DangerMenuItem");
        var trigger = style.Descendants(Presentation + "Trigger").Single(t => (string?)t.Attribute("Property") == "IsHighlighted");

        Assert.Equal("{StaticResource {x:Type MenuItem}}", (string?)style.Attribute("BasedOn"));
        Assert.Contains(trigger.Elements(Presentation + "Setter"), setter =>
            (string?)setter.Attribute("Property") == "Foreground" && (string?)setter.Attribute("Value") == "{DynamicResource ViolationBrush}");
    }

    [Fact]
    public void GroupByTagUsesTheAccentToggle()
    {
        var toggle = Builder().Descendants(Presentation + "ToggleButton").Single(t => (string?)t.Attribute("IsChecked") == "{Binding Zones.TagsEnabled}");

        Assert.Equal("{StaticResource AccentToggle}", (string?)toggle.Attribute("Style"));
    }

    [Fact]
    public void TheAccentToggleIsFilledWithTheIdentityAccentWhenOn()
    {
        var trigger = Style("AccentToggle").Descendants(Presentation + "Trigger").Single(t => (string?)t.Attribute("Property") == "IsChecked");

        Assert.Contains(trigger.Elements(Presentation + "Setter"), setter =>
            (string?)setter.Attribute("TargetName") == "Frame" && (string?)setter.Attribute("Property") == "Background"
            && (string?)setter.Attribute("Value") == "{DynamicResource ThemeAccentBrush}");
        Assert.Contains(trigger.Elements(Presentation + "Setter"), setter =>
            (string?)setter.Attribute("Property") == "Foreground" && (string?)setter.Attribute("Value") == "{DynamicResource WindowBackgroundBrush}");
    }

    private static XDocument Builder() => XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));

    private static XElement Style(string key) => XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/Themes/Controls.xaml"))
        .Descendants(Presentation + "Style").Single(style => (string?)style.Attribute(Xaml + "Key") == key);
}
