using System.Xml.Linq;

namespace CommanderDeckBuilder.Tests;

/// \brief The zone tabs are a segmented pill switcher and "Group by #tag" is a pill toggle on the same row (round 4, R7).
public sealed class ZoneSwitcherStyleTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    [Fact]
    public void TheZoneTabsSitInARoundedSegmentedStrip()
    {
        var style = ControlsStyle("TabControl");

        var strip = style.Descendants(Presentation + "TabPanel").Single(panel => (string?)panel.Attribute("IsItemsHost") == "True");
        var frame = strip.Ancestors(Presentation + "Border").First();
        Assert.NotNull(frame.Attribute("CornerRadius"));
        // Round 5: in the deck colors, like the header (identity gradient layer, primary outline).
        Assert.Equal("{DynamicResource ThemePrimaryBrush}", (string?)frame.Attribute("BorderBrush"));
        Assert.Contains(frame.Descendants(Presentation + "Border"), layer => (string?)layer.Attribute("Background") == "{DynamicResource ThemeHeaderGradientBrush}");
    }

    [Fact]
    public void TheSelectedZoneIsARaisedPillWithTheIdentityAccent()
    {
        var selected = ControlsStyle("TabItem").Descendants(Presentation + "Trigger")
            .Single(trigger => (string?)trigger.Attribute("Property") == "IsSelected");
        var setters = selected.Elements(Presentation + "Setter").Select(setter => ((string?)setter.Attribute("Property"), (string?)setter.Attribute("Value"))).ToArray();

        Assert.Contains(("Background", "{DynamicResource SurfaceBrush}"), setters);
        Assert.Contains(("BorderBrush", "{DynamicResource ThemeAccentBrush}"), setters);
    }

    [Fact]
    public void GroupByTagIsAnAccentToggleNextToTheZones()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));

        var toggle = view.Descendants(Presentation + "ToggleButton").Single(button => (string?)button.Attribute("IsChecked") == "{Binding Zones.TagsEnabled}");
        // Round 8 (R5): filled with the identity accent when on (was PillToggle).
        Assert.Equal("{StaticResource AccentToggle}", (string?)toggle.Attribute("Style"));
        Assert.DoesNotContain(view.Descendants(Presentation + "CheckBox"), box => (string?)box.Attribute("IsChecked") == "{Binding Zones.TagsEnabled}");
        Assert.Single(Controls().Descendants(Presentation + "Style"), style => (string?)style.Attribute(Xaml + "Key") == "AccentToggle");
    }

    private static XElement ControlsStyle(string targetType) =>
        Controls().Descendants(Presentation + "Style").Single(style => (string?)style.Attribute("TargetType") == targetType && style.Attribute(Xaml + "Key") is null);

    private static XDocument Controls() => XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/Themes/Controls.xaml"));
}
