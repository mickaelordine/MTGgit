using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The Info section next to the zones: color wheel, curve per color, tipping point, land-drop odds (round 13, slice 4).
public sealed class DeckInfoTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardSearchResult Shock = Cards.Card("Shock", "R", "Instant") with { ManaValue = 1 };
    private static readonly CardSearchResult Charm = Cards.Card("Izzet Charm", "U,R", "Instant") with { ManaValue = 2 };
    private static readonly CardSearchResult Dragon = Cards.Card("Shivan Dragon", "R", "Creature — Dragon") with { ManaValue = 6 };
    private static readonly CardSearchResult Mountain = Cards.Card("Mountain", "", "Basic Land — Mountain");

    [Fact]
    public async Task InfoIsTheSectionAfterTheThreeZonesThenNotes()
    {
        var (_, main) = await OpenAsync();

        Assert.Equal(5, main.Sections.Count);
        Assert.Equal(main.Zones.Tabs, main.Sections.Take(3));
        Assert.Same(main.Info, main.Sections[3]);
        Assert.Same(main.Zones.SelectedTab, main.SelectedSection);
        Assert.True(main.IsZoneShown);
    }

    [Fact]
    public async Task ShowingInfoKeepsTheLastZoneAndAZoneTabBringsTheCardsBack()
    {
        var (_, main) = await OpenAsync();
        var sideboard = DeckZonesViewModelTests.Tab(main, DeckZone.Sideboard);
        main.SelectedSection = sideboard;

        main.SelectedSection = main.Info;

        Assert.False(main.IsZoneShown);
        Assert.Same(sideboard, main.Zones.SelectedTab);
        main.SelectedSection = main.Zones.Tabs[0];
        Assert.True(main.IsZoneShown);
        Assert.Equal(DeckZone.Mainboard, main.Zones.SelectedTab?.Zone);
    }

    [Fact]
    public async Task TheInfoShowsColorSharesTippingPointAndAverage()
    {
        var (harness, main) = await OpenAsync();

        await main.Info.Update;

        // Pips: Shock R, Charm U + R, Dragon R R, Krenko R R (Commander) → R 6, U 1.
        Assert.Equal([('U', "14.3%"), ('R', "85.7%")], main.Info.ColorSlices.Select(slice => (slice.Color, slice.PercentText)));
        Assert.Equal(2, main.Info.TippingPoint);
        Assert.Equal("3.00", main.Info.AverageManaValueText);
        Assert.Equal("10 lands in 13 cards", main.Info.LandsText);
        Assert.Equal(["Blue", "Red"], main.Info.CurveSeries.Select(series => series.Name));
        Assert.Equal([0, 1, 1, 0, 0, 0, 1, 0, 0], main.Info.CurveSeries.Single(series => series.Color == 'R').Counts);
        Assert.Equal(["0", "1", "2", "3", "4", "5", "6", "7", "8+"], main.Info.CurveLabels);
    }

    [Fact]
    public async Task TheInfoShowsTheManaProductionReadAgainWhenTheSectionIsOpened()
    {
        var (harness, main) = await OpenAsync();
        await main.Info.Update;
        Assert.Empty(main.Info.ProductionSeries);

        harness.ManaCosts.Produced[Mountain.OracleId] = "R"; // the catalog sync ended after the deck was opened
        main.SelectedSection = main.Info;
        await main.Info.Update;

        var red = Assert.Single(main.Info.ProductionSeries);
        Assert.Equal(('R', "Red (10)"), (red.Color, red.Name));
        Assert.Equal([10, 0, 0, 0, 0, 0, 0, 0, 0, 0], red.Counts);
        Assert.Equal(["Lands", "0", "1", "2", "3", "4", "5", "6", "7", "8+"], main.Info.ProductionLabels);
    }

    [Fact]
    public void TheManaTableLaysOutItsLabelsAndRows() => Sta.Run(() =>
    {
        var table = new ManaCurveTable { Labels = new[] { "Lands", "0" }, Series = new[] { new ManaCurveSeries('G', "Green (3)", [2, 1]) } };
        table.Measure(new System.Windows.Size(600, 400));
        table.Arrange(new System.Windows.Rect(0, 0, 600, 400));
        table.UpdateLayout();

        Assert.Equal(["Lands", "0", "Green (3)", "2", "1"], Texts(table));
    });

    private static IEnumerable<string> Texts(System.Windows.DependencyObject element) =>
        Enumerable.Range(0, System.Windows.Media.VisualTreeHelper.GetChildrenCount(element))
            .Select(index => System.Windows.Media.VisualTreeHelper.GetChild(element, index))
            .SelectMany(child => child is System.Windows.Controls.TextBlock text ? [text.Text] : Texts(child));

    [Fact]
    public async Task TheOddsStartFromTheTippingPointAndFollowTheSelections()
    {
        var (_, main) = await OpenAsync();
        await main.Info.Update;
        var info = main.Info;

        Assert.Equal((2, 2, 2, 2), (info.MissingDrops, info.ScrewLands, info.ExcessLands, info.FloodTurn));
        Assert.Equal(Percent(LandDropOdds.ScrewChance(13, 10, 2, 2)), info.ScrewText);
        Assert.Equal(Percent(LandDropOdds.FloodChance(13, 10, 2, 2)), info.FloodText);
        Assert.Equal("Based on your selections that means drawing 2 or more lands in the first 3 turns. In addition to drawing no more than 3 lands in your first 2 turns.", info.SweetSpotDescription);

        info.FloodTurn = 4;
        info.ExcessLands = 1;

        Assert.Equal(Percent(LandDropOdds.FloodChance(13, 10, 1, 4)), info.FloodText);
        Assert.Contains("no more than 4 lands in your first 4 turns", info.SweetSpotDescription, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASelectionTheUserChangedStaysWhenTheTippingPointMoves()
    {
        var (harness, main) = await OpenAsync();
        await main.Info.Update;
        main.Info.FloodTurn = 5;

        harness.Session.Edit(deck => deck.RemoveCard("print-" + Shock.OracleId, DeckZone.Mainboard));
        await main.Info.Update;

        // Nonland: Charm 2, Dragon 6 → tipping point 2 still; remove Charm too → 6.
        harness.Session.Edit(deck => deck.RemoveCard("print-" + Charm.OracleId, DeckZone.Mainboard));
        await main.Info.Update;

        Assert.Equal((6, 6, 5), (main.Info.TippingPoint, main.Info.ScrewLands, main.Info.FloodTurn));
    }

    [Fact]
    public async Task TheLandOptionsNameTheTippingPointAndTheAverage()
    {
        var (_, main) = await OpenAsync();
        await main.Info.Update;

        var labels = main.Info.LandOptions.Select(option => option.Label).ToArray();

        Assert.Equal(8, labels.Length);
        Assert.Equal("2 (Tipping Point)", labels[1]);
        Assert.Equal("3 (Avg. CMC)", labels[2]);
        Assert.Equal("1", labels[0]);
    }

    [Fact]
    public async Task EditingTheDeckRefreshesTheInfo()
    {
        var (harness, main) = await OpenAsync();
        await main.Info.Update;

        harness.Session.Edit(deck => deck.RemoveCard("print-" + Dragon.OracleId, DeckZone.Mainboard));
        await main.Info.Update;

        Assert.Equal("1.50", main.Info.AverageManaValueText);
    }

    [Fact]
    public void TheSectionsReplaceTheZoneTabsInTheSwitcherAndInfoHidesTheOrderBar()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));
        var tabs = view.Descendants(Presentation + "TabControl").Single();

        Assert.Equal(("{Binding Sections}", "{Binding SelectedSection}"), ((string?)tabs.Attribute("ItemsSource"), (string?)tabs.Attribute("SelectedItem")));
        Assert.Contains(tabs.Descendants(), element => element.Name.LocalName == "DonutChart" && (string?)element.Attribute("Slices") == "{Binding ColorSlices}");
        Assert.Contains(tabs.Descendants(), element => element.Name.LocalName == "ManaCurveChart"
            && (string?)element.Attribute("Series") == "{Binding CurveSeries}" && (string?)element.Attribute("Marker") == "{Binding TippingPoint}");
        Assert.Contains(tabs.Descendants(), element => element.Name.LocalName == "ManaCurveChart" && (string?)element.Attribute("Series") == "{Binding ProductionSeries}");
        var orderBar = view.Descendants(Presentation + "StackPanel")
            .Single(panel => panel.Elements().Any(element => (string?)element.Attribute("IsChecked") == "{Binding Zones.TagsEnabled}"));
        Assert.Equal("{Binding IsZoneShown, Converter={StaticResource BoolToVisibility}}", (string?)orderBar.Attribute("Visibility"));
    }

    private static string Percent(double value) => (value * 100).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "%";

    /// \brief Krenko commands; Mainboard: Shock, Izzet Charm, Shivan Dragon, 10 Mountain.
    private static async Task<(UiHarness Harness, MainWindowViewModel Main)> OpenAsync()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.ManaCosts.Costs[Cards.Krenko.OracleId] = "{4}{R}{R}";
        harness.ManaCosts.Costs[Shock.OracleId] = "{R}";
        harness.ManaCosts.Costs[Charm.OracleId] = "{U}{R}";
        harness.ManaCosts.Costs[Dragon.OracleId] = "{4}{R}{R}";
        harness.Session.Edit(deck =>
        {
            deck.AddCard(Cards.Krenko.OracleId, "krenko", DeckZone.Commander, oracleCard: OracleCard.From(Cards.Krenko));
            foreach (var card in new[] { Shock, Charm, Dragon, Mountain })
            {
                deck.AddCard(card.OracleId, "print-" + card.OracleId, DeckZone.Mainboard, oracleCard: OracleCard.From(card));
            }

            deck.AddCopies("print-" + Mountain.OracleId, 9, DeckZone.Mainboard);
        });
        await harness.Session.PendingSave;
        return (harness, main);
    }
}
