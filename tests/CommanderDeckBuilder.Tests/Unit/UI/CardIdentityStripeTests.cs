using System.Globalization;
using System.Windows.Media;
using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The stripe on the left of a card row is in the card's color identity, so the deck's main colors show at a
/// glance (round 15).
public sealed class CardIdentityStripeTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardIdentityBrushConverter Converter = new();

    [Fact]
    public void AMonocoloredCardHasTheStripeOfItsManaColor()
    {
        var brush = Assert.IsType<SolidColorBrush>(Convert("G"));

        Assert.Equal(IdentityPalette.ManaColor('G'), brush.Color);
    }

    [Fact]
    public void AColorlessCardHasAGrayStripe()
    {
        var brush = Assert.IsType<SolidColorBrush>(Convert("C"));

        Assert.Equal(ManaColorBrushConverter.ColorOf('C'), brush.Color);
    }

    [Fact]
    public void AMulticoloredCardHasOneEqualBandPerColorInWubrgOrder()
    {
        var brush = Assert.IsType<LinearGradientBrush>(Convert("G,U,B"));

        // Hard stops: every color starts where the previous one ends (a third each), top to bottom.
        Assert.Equal(
            [('U', 0.0), ('U', 0.333333), ('B', 0.333333), ('B', 0.666667), ('G', 0.666667), ('G', 1.0)],
            brush.GradientStops.Select(stop => (ColorOf(stop.Color), Math.Round(stop.Offset, 6))));
        Assert.Equal((0.5, 0.0, 0.5, 1.0), (brush.StartPoint.X, brush.StartPoint.Y, brush.EndPoint.X, brush.EndPoint.Y));
    }

    [Fact]
    public void TheCardRowStripeUsesTheCardIdentity()
    {
        var row = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"))
            .Descendants(Presentation + "DataTemplate")
            .Single(template => (string?)template.Attribute(XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml") + "Key") == "DeckEntryTemplate")
            .Element(Presentation + "Border")!;
        var baseSetters = row.Descendants(Presentation + "Style").First().Elements(Presentation + "Setter")
            .Select(setter => ((string?)setter.Attribute("Property"), (string?)setter.Attribute("Value")));

        Assert.Equal("3,0,0,0", (string?)row.Attribute("BorderThickness"));
        Assert.Contains(("BorderBrush", "{Binding CardColorIdentity, Converter={StaticResource CardIdentityBrush}}"), baseSetters);
    }

    private static object Convert(string identity) =>
        Converter.Convert(ColorIdentity.Parse(identity), typeof(Brush), null!, CultureInfo.InvariantCulture);

    private static char ColorOf(Color color) => "WUBRG".Single(symbol => IdentityPalette.ManaColor(symbol) == color);
}
