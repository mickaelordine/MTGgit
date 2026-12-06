using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Xml.Linq;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Every control follows the base theme, also inside popups and menus (separate visual trees).
public sealed class ReadableThemeTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public void TextInsideAThemedPanelUsesTheThemeTextColor()
    {
        Sta.Run(() =>
        {
            var panel = new Border();
            panel.Resources.MergedDictionaries.Add(Dictionary("Themes/BaseTheme.xaml"));
            panel.Resources.MergedDictionaries.Add(Dictionary("Themes/Controls.xaml"));
            panel.Style = (Style)panel.FindResource("PanelBorder");
            var text = new TextBlock();
            panel.Child = text;

            // A panel sets its own text color, so it stays readable where nothing is inherited (popups, menus).
            Assert.Equal(((SolidColorBrush)panel.FindResource("WindowForegroundBrush")).Color, ((SolidColorBrush)text.Foreground).Color);
        });
    }

    [Theory]
    [InlineData("Button")]
    [InlineData("TabItem")]
    [InlineData("ContextMenu")]
    [InlineData("MenuItem")]
    [InlineData("Separator")]
    [InlineData("ListBox")]
    [InlineData("ListBoxItem")]
    [InlineData("CheckBox")]
    [InlineData("ToolTip")]
    public void EveryCommonControlHasAThemedStyle(string control)
    {
        var styles = ControlsXaml().Root!.Elements(Presentation + "Style");

        Assert.Contains(styles, style => (string?)style.Attribute("TargetType") == control && style.Attribute(XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml") + "Key") is null);
    }

    [Fact]
    public void ButtonsAndMenuItemsGiveHoverFeedbackFromTheTheme()
    {
        var styles = ControlsXaml().Root!.Elements(Presentation + "Style").ToArray();

        foreach (var control in new[] { "Button", "MenuItem", "ListBoxItem", "TabItem" })
        {
            var style = styles.Single(style => (string?)style.Attribute("TargetType") == control && style.Attribute(XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml") + "Key") is null);
            Assert.Contains(style.Descendants(Presentation + "Trigger"),
                trigger => (string?)trigger.Attribute("Property") is "IsMouseOver" or "IsHighlighted");
        }
    }

    [Fact]
    public void TheSharedStylesUseOnlyThemeColors()
    {
        var text = System.IO.File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/Themes/Controls.xaml"));

        Assert.DoesNotMatch(new Regex("\"#[0-9A-Fa-f]{6,8}\""), text);
    }

    [Fact]
    public void TheHoverColorExistsInBothBaseThemes()
    {
        Assert.Contains("SurfaceHoverBrush", BaseThemeService.ResourceKeys);
        var theme = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/Themes/BaseTheme.xaml"));
        Assert.Contains(theme.Descendants(), element => element.Attributes().Any(attribute => attribute.Name.LocalName == "Key" && attribute.Value == "SurfaceHoverBrush"));
    }

    private static XDocument ControlsXaml() => XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/Themes/Controls.xaml"));

    private static ResourceDictionary Dictionary(string path)
    {
        _ = System.IO.Packaging.PackUriHelper.UriSchemePack; // registers the pack:// scheme outside an Application
        return new ResourceDictionary { Source = new Uri($"pack://application:,,,/CommanderDeckBuilder.UI;component/{path}") };
    }
}
