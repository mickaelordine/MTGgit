using System.IO;
using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

public sealed class DeckZonesViewModelTests
{
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");
    private static readonly CardSearchResult Island = Cards.Card("Island", "U", "Basic Land — Island");
    private static readonly CardSearchResult Shock = Cards.Card("Shock", "R", "Instant");

    [Fact]
    public void NoDeckMeansNoZoneTabs()
    {
        var harness = new UiHarness();

        Assert.Empty(harness.CreateMainViewModel().Zones.Tabs);
    }

    [Fact]
    public async Task OpeningADeckShowsMainboardSideboardAndConsideringTabs()
    {
        var (_, main) = await OpenDeckAsync();

        Assert.Equal(
            [DeckZone.Mainboard, DeckZone.Sideboard, DeckZone.Considering],
            main.Zones.Tabs.Select(tab => tab.Zone));
    }

    [Fact]
    public async Task AnAddedCardAppearsInTheMainboardTabUnderItsCategory()
    {
        var (harness, main) = await OpenDeckAsync();

        Add(harness, Shock);

        var mainboard = Tab(main, DeckZone.Mainboard);
        var group = Assert.Single(mainboard.Groups);
        Assert.Equal("Instant", group.Name);
        Assert.Equal("Shock", Assert.Single(group.Entries).CardName);
        Assert.Empty(Tab(main, DeckZone.Sideboard).Groups);
    }

    [Fact]
    public async Task TabTitleCountsEveryCopyInTheZone()
    {
        var (harness, main) = await OpenDeckAsync();

        Add(harness, SolRing);
        Add(harness, Island);
        Add(harness, Island);

        Assert.Equal(3, Tab(main, DeckZone.Mainboard).CardCount);
        Assert.Equal("Mainboard (3)", Tab(main, DeckZone.Mainboard).Title);
        Assert.Equal("Sideboard (0)", Tab(main, DeckZone.Sideboard).Title);
    }

    [Fact]
    public async Task MovingAnEntryTakesItToTheOtherTab()
    {
        var (harness, main) = await OpenDeckAsync();
        Add(harness, Shock);
        var entry = Entries(main, DeckZone.Mainboard).Single();

        main.Zones.MoveToSideboardCommand.Execute(entry);

        Assert.Empty(Entries(main, DeckZone.Mainboard));
        Assert.Equal("Shock", Entries(main, DeckZone.Sideboard).Single().CardName);

        main.Zones.MoveToConsideringCommand.Execute(entry);
        main.Zones.MoveToMainboardCommand.Execute(entry);
        Assert.Single(Entries(main, DeckZone.Mainboard));
    }

    [Fact]
    public async Task PlusAndMinusChangeTheQuantityAndTheLastMinusRemovesTheCard()
    {
        var (harness, main) = await OpenDeckAsync();
        Add(harness, Island);
        var entry = Entries(main, DeckZone.Mainboard).Single();

        main.Zones.IncrementCommand.Execute(entry);
        Assert.Equal(2, Tab(main, DeckZone.Mainboard).CardCount);

        main.Zones.DecrementCommand.Execute(entry);
        main.Zones.DecrementCommand.Execute(entry);
        Assert.Empty(Entries(main, DeckZone.Mainboard));
    }

    [Fact]
    public async Task RemoveTakesEveryCopyOut()
    {
        var (harness, main) = await OpenDeckAsync();
        Add(harness, Island);
        Add(harness, Island);

        main.Zones.RemoveCommand.Execute(Entries(main, DeckZone.Mainboard).Single());

        Assert.Equal(0, Tab(main, DeckZone.Mainboard).CardCount);
    }

    [Fact]
    public async Task OffColorEntriesAreFlaggedInTheTabsAfterACommanderChange()
    {
        var (harness, main) = await OpenDeckAsync();
        Add(harness, Shock);

        await CommanderChangeTests.ChooseCommanderAsync(harness, main, Cards.Brago);

        Assert.True(Entries(main, DeckZone.Mainboard).Single().HasColorIdentityViolation);
    }

    [Fact]
    public void ViolationDotIsARedEllipseWithTooltipBoundToTheViolationFlag()
    {
        var window = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/MainWindow.xaml"));

        var dot = Assert.Single(window.Descendants().Where(element => element.Name.LocalName == "Ellipse"
            && (string?)element.Attribute("Fill") == "#FF3B30"));
        Assert.Equal(
            "Color Identity Violation: Card colors exceed Commander's Color Identity",
            (string?)dot.Attribute("ToolTip"));
        Assert.Equal(
            "{Binding HasColorIdentityViolation, Converter={StaticResource BoolToVisibility}}",
            (string?)dot.Attribute("Visibility"));
    }

    internal static async Task<(UiHarness Harness, MainWindowViewModel Main)> OpenDeckAsync(CardSearchResult? commander = null)
    {
        var harness = new UiHarness();
        var main = await UiHarness.WithCommanderAsync(harness, commander ?? Cards.Krenko);
        return (harness, main);
    }

    internal static void Add(UiHarness harness, CardSearchResult card)
    {
        var printing = harness.Printings.Printings.TryGetValue(Guid.Parse(card.OracleId), out var known)
            ? known[0]
            : harness.Printings.Add(card, "TST", "1", new DateOnly(2024, 1, 1));
        harness.Session.AddToMainboard(card, printing);
    }

    internal static DeckListViewModel Tab(MainWindowViewModel main, DeckZone zone) =>
        main.Zones.Tabs.Single(tab => tab.Zone == zone);

    internal static IReadOnlyList<DeckCardEntry> Entries(MainWindowViewModel main, DeckZone zone) =>
        Tab(main, zone).Groups.SelectMany(group => group.Entries).ToArray();
}
