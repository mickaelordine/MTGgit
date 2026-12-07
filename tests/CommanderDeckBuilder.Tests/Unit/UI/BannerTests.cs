using System.Globalization;
using System.Xml.Linq;

namespace CommanderDeckBuilder.Tests;

/// \brief The identity banner is clearly visible and its text stays readable (round 8, R4).
public sealed class BannerTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Theory]
    [InlineData("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml")]
    [InlineData("src/CommanderDeckBuilder.UI/HomeView.xaml")]
    public void TheIdentityLayerIsMostlyOpaque(string view)
    {
        var layer = XDocument.Load(XamlFiles.Path(view)).Descendants(Presentation + "Border")
            .Single(border => (string?)border.Attribute("Background") == "{DynamicResource ThemeHeaderGradientBrush}");

        Assert.True(double.Parse((string)layer.Attribute("Opacity")!, CultureInfo.InvariantCulture) >= 0.8);
    }

    [Fact]
    public void TheDeckTitleHasAShadowSoItReadsOnLightColors()
    {
        var title = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml")).Descendants(Presentation + "TextBlock")
            .Single(text => (string?)text.Attribute("Text") == "{Binding DeckName}");

        Assert.Contains(title.Parent!.Elements(Presentation + "StackPanel.Effect").Elements(), effect => effect.Name.LocalName == "DropShadowEffect");
    }
}
