using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The printing selector leaves out printings without a price and shows the price of each one (round 9, R9).
public sealed class PrintingSelectorPriceTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");

    [Fact]
    public async Task PrintingsWithoutAPriceAreLeftOut()
    {
        var shown = await ShowAsync(lea: default, c21: new CardPrice(2m, null), cmm: new CardPrice(1.2m, 1.5m));

        Assert.Equal(["CMM", "C21"], shown.Options.Select(option => option.Printing.SetCode));
        Assert.Equal("C21", shown.SelectedOption!.Printing.SetCode);
    }

    [Fact]
    public async Task TheCurrentPrintingStaysListedEvenWithoutAPrice()
    {
        var shown = await ShowAsync(lea: new CardPrice(900m, null), c21: default, cmm: new CardPrice(1.2m, 1.5m));

        Assert.Equal(["CMM", "C21", "LEA"], shown.Options.Select(option => option.Printing.SetCode));
        Assert.Equal("C21", shown.SelectedOption!.Printing.SetCode);
    }

    [Fact]
    public async Task ACardWithoutAnyPricedPrintingListsThemAll()
    {
        var shown = await ShowAsync(lea: default, c21: default, cmm: default);

        Assert.Equal(["CMM", "C21", "LEA"], shown.Options.Select(option => option.Printing.SetCode));
    }

    [Fact]
    public async Task EveryPrintingShowsItsPrice()
    {
        var shown = await ShowAsync(lea: default, c21: new CardPrice(2m, null), cmm: new CardPrice(1.2m, 1.5m));

        Assert.Equal(["€1.20 · $1.50", "€2.00"], shown.Options.Select(option => option.PriceText));
    }

    [Fact]
    public void ThePriceIsShownUnderEachPrinting()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/PrintingSelectorView.xaml"));

        var texts = view.Descendants(Presentation + "DataTemplate").Single().Descendants(Presentation + "TextBlock")
            .Select(text => (string?)text.Attribute("Text")).ToArray();
        Assert.Equal(["{Binding Label}", "{Binding PriceText}"], texts);
    }

    private static async Task<PrintingSelectorViewModel> ShowAsync(CardPrice lea, CardPrice c21, CardPrice cmm)
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.Printings.Add(SolRing, "LEA", "270", new DateOnly(1993, 8, 5), lea);
        var current = harness.Printings.Add(SolRing, "C21", "263", new DateOnly(2021, 4, 23), c21);
        harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4), cmm);
        harness.Session.AddToMainboard(SolRing, current);
        var entry = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single(card => card.CardName == "Sol Ring");
        PrintingSelectorViewModel? shown = null;
        harness.Dialogs.OnPrintingSelector = selector => { shown = selector; return false; };

        await main.Zones.ChangePrintingCommand.ExecuteAsync(entry);

        return shown!;
    }
}
