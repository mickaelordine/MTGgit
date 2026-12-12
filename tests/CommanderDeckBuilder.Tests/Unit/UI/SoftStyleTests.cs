using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Xml.Linq;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief A softer, Apple-like look: system palette, Segoe UI Variable, rounder corners, borderless controls with soft
/// transitions, thin scroll bars, a switch instead of a check box, rounded card pictures (round 10).
public sealed class SoftStyleTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    [Theory]
    [InlineData(BaseTheme.Dark, "WindowBackgroundBrush", "#FF1C1C1E")]
    [InlineData(BaseTheme.Dark, "SurfaceBrush", "#FF2C2C2E")]
    [InlineData(BaseTheme.Dark, "SurfaceAltBrush", "#FF3A3A3C")]
    [InlineData(BaseTheme.Dark, "MutedForegroundBrush", "#FF98989F")]
    [InlineData(BaseTheme.Dark, "AccentBrush", "#FF0A84FF")]
    [InlineData(BaseTheme.Light, "WindowBackgroundBrush", "#FFF2F2F7")]
    [InlineData(BaseTheme.Light, "SurfaceBrush", "#FFFFFFFF")]
    [InlineData(BaseTheme.Light, "SurfaceAltBrush", "#FFE9E9EE")]
    [InlineData(BaseTheme.Light, "WindowForegroundBrush", "#FF1D1D1F")]
    [InlineData(BaseTheme.Light, "AccentBrush", "#FF007AFF")]
    public void TheBasePaletteUsesTheAppleSystemColors(BaseTheme theme, string key, string expected)
    {
        Sta.Run(() =>
        {
            var resources = new ResourceDictionary();
            new BaseThemeService(resources).Apply(theme);

            Assert.Equal(expected, ((SolidColorBrush)resources[key]).Color.ToString());
        });
    }

    [Fact]
    public void TextOnAnAccentFillIsWhiteInBothThemes()
    {
        Assert.Contains("OnAccentBrush", BaseThemeService.ResourceKeys);
        Sta.Run(() =>
        {
            var resources = new ResourceDictionary();
            var themes = new BaseThemeService(resources);
            Assert.Equal(Colors.White, ((SolidColorBrush)resources["OnAccentBrush"]).Color);
            themes.Apply(BaseTheme.Light);
            Assert.Equal(Colors.White, ((SolidColorBrush)resources["OnAccentBrush"]).Color);
        });
    }

    [Fact]
    public void TheWindowUsesSegoeUiVariableWithSmoothText()
    {
        var window = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/MainWindow.xaml")).Root!;

        Assert.Equal("{DynamicResource AppFont}", (string?)window.Attribute("FontFamily"));
        Assert.Equal("Ideal", (string?)window.Attribute("TextOptions.TextFormattingMode"));
        var font = Resource("AppFont");
        Assert.StartsWith("Segoe UI Variable", font.Value, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ControlCornerRadius", "10")]
    [InlineData("PanelCornerRadius", "16")]
    public void CornersAreRounder(string key, string radius)
    {
        Assert.Equal(radius, Resource(key).Value);
    }

    [Fact]
    public void PanelsAreBorderlessCardsWithTheRoundPanelCorner()
    {
        var setters = Setters(KeyedStyle("PanelBorder"));

        Assert.Equal("0", setters["BorderThickness"]);
        Assert.Equal("{StaticResource PanelCornerRadius}", setters["CornerRadius"]);
    }

    [Fact]
    public void ButtonsAreBorderlessAndFadeTheirHoverAndPress()
    {
        var style = DefaultStyle("Button");

        Assert.Equal("0", Setters(style)["BorderThickness"]);
        var animations = style.Descendants(Presentation + "DoubleAnimation").ToArray();
        Assert.NotEmpty(animations);
        Assert.All(animations, animation => Assert.Equal("Sheen", (string?)animation.Attribute("Storyboard.TargetName")));
    }

    [Fact]
    public void TheDefaultButtonIsFilledWithTheSystemAccent()
    {
        var isDefault = DefaultStyle("Button").Descendants(Presentation + "Trigger").Single(trigger => (string?)trigger.Attribute("Property") == "IsDefault");
        var setters = isDefault.Elements(Presentation + "Setter").Select(setter => ((string?)setter.Attribute("Property"), (string?)setter.Attribute("Value"))).ToArray();

        Assert.Contains(("Background", "{DynamicResource AccentBrush}"), setters);
        Assert.Contains(("Foreground", "{DynamicResource OnAccentBrush}"), setters);
    }

    [Fact]
    public void ScrollBarsAreThinRoundedThumbs()
    {
        var style = DefaultStyle("ScrollBar");

        Assert.Contains(style.Descendants(Presentation + "Track"), track => track.Attribute("Name") is not null || track.Attributes().Any(attribute => attribute.Name == Xaml + "Name"));
        Assert.Contains(KeyedStyle("ScrollThumb").Descendants(Presentation + "Border"), border => (string?)border.Attribute("CornerRadius") == "4");
        Assert.Equal("8", Setters(style)["Width"]);
    }

    [Fact]
    public void CheckBoxesAreSwitches()
    {
        var style = DefaultStyle("CheckBox");

        var knob = Assert.Single(style.Descendants(Presentation + "Ellipse"), ellipse => (string?)ellipse.Attribute(Xaml + "Name") == "Knob");
        Assert.NotNull(knob);
        Assert.Contains(style.Descendants(Presentation + "Trigger"), trigger => (string?)trigger.Attribute("Property") == "IsChecked");
    }

    [Fact]
    public void ComboBoxesAreRoundedWithARoundedDropDown()
    {
        var style = DefaultStyle("ComboBox");

        Assert.Contains(style.Descendants(Presentation + "Popup"), popup => (string?)popup.Attribute(Xaml + "Name") == "PART_Popup");
        Assert.Contains(style.Descendants(Presentation + "Border"), border => (string?)border.Attribute("CornerRadius") == "{StaticResource ControlCornerRadius}");
    }

    [Fact]
    public void RoundedClipCutsTheCornersOfAnElementAndFollowsItsSize()
    {
        Sta.Run(() =>
        {
            var image = new Border();
            RoundedClip.SetCornerRadius(image, 12);
            image.Measure(new Size(200, 280));
            image.Arrange(new Rect(0, 0, 200, 280));
            RoundedClip.Update(image);

            var clip = Assert.IsType<RectangleGeometry>(image.Clip);
            Assert.Equal(new Rect(0, 0, 200, 280), clip.Rect);
            Assert.Equal(12, clip.RadiusX);
            Assert.Equal(12, clip.RadiusY);
        });
    }

    [Theory]
    [InlineData("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml")]
    [InlineData("src/CommanderDeckBuilder.UI/HiddenGemsView.xaml")]
    [InlineData("src/CommanderDeckBuilder.UI/PrintingSelectorView.xaml")]
    public void CardPicturesHaveRoundedCorners(string path)
    {
        var images = XDocument.Load(XamlFiles.Path(path)).Descendants(Presentation + "Image").ToArray();

        Assert.NotEmpty(images);
        Assert.All(images, image => Assert.NotNull(image.Attribute("local.RoundedClip.CornerRadius") ?? image.Attributes().FirstOrDefault(attribute => attribute.Name.LocalName == "RoundedClip.CornerRadius")));
    }

    [Fact]
    public void DialogsFloatOnASoftShadow()
    {
        var window = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/MainWindow.xaml"));
        var frame = window.Descendants(Presentation + "ItemsControl").Single(control => (string?)control.Attribute(Xaml + "Name") == "DialogLayer")
            .Descendants(Presentation + "Border").First();

        Assert.Equal("18", (string?)frame.Attribute("CornerRadius"));
        Assert.Contains(frame.Descendants(Presentation + "DropShadowEffect"), _ => true);
    }

    [Theory]
    [InlineData("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml", "{Binding DeckName}")]
    [InlineData("src/CommanderDeckBuilder.UI/HiddenGemsView.xaml", "💎 Hidden Gems")]
    [InlineData("src/CommanderDeckBuilder.UI/HomeView.xaml", "Your decks")]
    public void HeaderTitlesAreWhiteOnASoftShadowInBothThemes(string path, string title)
    {
        var text = XDocument.Load(XamlFiles.Path(path)).Descendants(Presentation + "TextBlock").First(block => (string?)block.Attribute("Text") == title);

        var carrier = text.AncestorsAndSelf().First(element =>
            element.Attributes().Any(attribute => attribute.Name.LocalName is "Foreground" or "TextElement.Foreground" && attribute.Value == "{DynamicResource OnAccentBrush}"));
        Assert.Contains(carrier.Descendants(Presentation + "DropShadowEffect"), shadow => (string?)shadow.Attribute("Color") == "Black");
        Assert.Equal("{StaticResource DisplayFont}", (string?)text.Attribute("FontFamily"));
    }

    [Fact]
    public void TheDropDownChevronIsASystemIcon()
    {
        var chevron = KeyedStyle("ComboToggle").Descendants(Presentation + "TextBlock").Single();

        Assert.Equal("{StaticResource IconFont}", (string?)chevron.Attribute("FontFamily"));
        Assert.StartsWith("Segoe Fluent Icons", Resource("IconFont").Value, StringComparison.Ordinal);
    }

    private static XElement Resource(string key) =>
        Controls().Root!.Elements().Single(element => (string?)element.Attribute(Xaml + "Key") == key);

    private static XElement KeyedStyle(string key) =>
        Controls().Descendants(Presentation + "Style").Single(style => (string?)style.Attribute(Xaml + "Key") == key);

    private static XElement DefaultStyle(string targetType) =>
        Controls().Descendants(Presentation + "Style").Single(style => (string?)style.Attribute("TargetType") == targetType && style.Attribute(Xaml + "Key") is null);

    private static Dictionary<string, string?> Setters(XElement style) =>
        style.Elements(Presentation + "Setter").ToDictionary(setter => (string)setter.Attribute("Property")!, setter => (string?)setter.Attribute("Value"));

    private static XDocument Controls() => XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/Themes/Controls.xaml"));
}
