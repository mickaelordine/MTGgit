using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The price under the card preview and the deck price in the footer (round 6, R7).
public sealed class PriceTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");
    private static readonly CardSearchResult Forest = Cards.Card("Forest", "", "Basic Land — Forest");

    [Fact]
    public async Task HoveringACardShowsThePriceOfItsPrinting()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4), new CardPrice(1.2m, 1.5m));
        harness.Session.AddToMainboard(SolRing, harness.Printings.Printings[Guid.Parse(SolRing.OracleId)][0]);
        var entry = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single(card => card.CardName == "Sol Ring");

        await main.HoverEntryCommand.ExecuteAsync(entry);

        Assert.Equal("€1.20 · $1.50", main.Preview.PriceText);
    }

    [Fact]
    public async Task APrintingWithoutPricesSaysSo()
    {
        var harness = new UiHarness();
        var preview = new CardPreviewViewModel(harness.ImageCache, harness.Printings);
        harness.Printings.Add(SolRing, "PXYZ", "1", new DateOnly(2020, 1, 1));

        await preview.ShowSearchResultCommand.ExecuteAsync(SolRing);

        Assert.Equal("No price", preview.PriceText);
    }

    [Fact]
    public async Task TheBuilderShowsTheDeckPriceAndKeepsItCurrent()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        var ring = harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4), new CardPrice(1.2m, 1.5m));
        var forest = harness.Printings.Add(Forest, "UST", "216", new DateOnly(2017, 12, 8), new CardPrice(0.1m, null));

        harness.Session.AddToMainboard(SolRing, ring);
        harness.Session.AddToMainboard(Forest, forest, count: 10);
        await main.DeckPriceUpdate;

        Assert.Equal("Deck €2.20 · $1.50", main.DeckPriceText);

        harness.Session.AddToMainboard(Cards.Card("Arcane Signet", ""), harness.Printings.Add(Cards.Card("Arcane Signet", ""), "CMM", "1", new DateOnly(2023, 8, 4)));
        await main.DeckPriceUpdate;

        Assert.Equal("Deck €2.20 · $1.50 · 1 card without price", main.DeckPriceText);
    }

    [Fact]
    public void ThePriceShowsUnderThePreviewAndTheDeckPriceInTheFooter()
    {
        var builder = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));
        var window = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/MainWindow.xaml"));

        Assert.Contains(builder.Descendants(Presentation + "TextBlock"), text => (string?)text.Attribute("Text") == "{Binding Preview.PriceText}");
        var footer = window.Descendants(Presentation + "DockPanel").First(panel => panel.Elements(Presentation + "CheckBox").Any());
        var afterTheme = footer.Elements().SkipWhile(element => element.Name != Presentation + "CheckBox").Skip(1).First();
        Assert.Equal("{Binding Builder.DeckPriceText}", (string?)afterTheme.Attribute("Text"));
        Assert.Equal("{Binding IsBuilderShown, Converter={StaticResource BoolToVisibility}}", (string?)afterTheme.Attribute("Visibility"));
    }
}
