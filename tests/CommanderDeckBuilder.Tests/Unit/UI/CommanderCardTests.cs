using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The Commander shows up in the deck list like the other cards, but never joins the 99.
public sealed class CommanderCardTests
{
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");

    [Fact]
    public async Task ANewDeckListsItsCommandersFirstInTheMainboardWithTheirNewestPrinting()
    {
        var harness = new UiHarness();
        harness.Printings.Add(Cards.Tymna, "C16", "48", new DateOnly(2016, 11, 11));
        var newest = harness.Printings.Add(Cards.Tymna, "CMM", "50", new DateOnly(2023, 8, 4));
        harness.Printings.Add(Cards.Kraum, "C16", "38", new DateOnly(2016, 11, 11));
        var main = harness.CreateMainViewModel();

        await harness.Session.CreateDeckAsync("Partners", Cards.Tymna, Cards.Kraum);
        DeckZonesViewModelTests.Add(harness, SolRing);

        var mainboard = DeckZonesViewModelTests.Tab(main, DeckZone.Mainboard);
        var commanders = mainboard.Groups[0];
        Assert.Equal(DeckViewProjection.CommanderGroupName, commanders.Name);
        Assert.Equal(["Tymna the Weaver", "Kraum, Ludevic's Opus"], commanders.Entries.Select(entry => entry.CardName));
        Assert.Equal(newest.ScryfallId.ToString("D"), commanders.Entries.First().SelectedPrintingScryfallId);
        Assert.Equal("Mainboard (3)", mainboard.Title);
        Assert.All(commanders.Entries, entry => Assert.Equal(DeckZone.Commander, entry.Zone));
    }

    [Fact]
    public async Task ANewDeckListsItsCommanderInItsCheapestPrinting()
    {
        var harness = new UiHarness();
        var cheapest = harness.Printings.Add(Cards.Krenko, "M13", "141", new DateOnly(2012, 7, 13), new CardPrice(0.30m, null));
        harness.Printings.Add(Cards.Krenko, "RVR", "125", new DateOnly(2024, 1, 12), new CardPrice(0.90m, null));

        await harness.Session.CreateDeckAsync("Goblins", Cards.Krenko, null);

        Assert.Equal(cheapest.ScryfallId.ToString("D"), Assert.Single(harness.Session.Deck!.Entries).SelectedPrintingScryfallId);
    }

    [Fact]
    public async Task ACommanderWithoutAKnownPrintingStillStartsTheDeck()
    {
        var harness = new UiHarness();

        await harness.Session.CreateDeckAsync("Goblins", Cards.Krenko, null);

        Assert.NotNull(harness.Session.Deck);
        Assert.Empty(harness.Session.Deck.Entries);
    }

    [Fact]
    public async Task TheCommanderCardOffersNoQuantityZoneOrRemoveAction()
    {
        var (harness, main) = await KrenkoDeckAsync();
        var krenko = DeckZonesViewModelTests.Tab(main, DeckZone.Mainboard).Groups[0].Entries.Single();
        DeckZonesViewModelTests.Add(harness, SolRing);
        var solRing = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single(entry => entry.CardName == "Sol Ring");

        Assert.False(main.Zones.IncrementCommand.CanExecute(krenko));
        Assert.False(main.Zones.DecrementCommand.CanExecute(krenko));
        Assert.False(main.Zones.RemoveCommand.CanExecute(krenko));
        Assert.False(main.Zones.MoveToSideboardCommand.CanExecute(krenko));
        Assert.True(main.Zones.ChangePrintingCommand.CanExecute(krenko));
        Assert.True(main.Zones.IncrementCommand.CanExecute(solRing));
    }

    [Fact]
    public async Task TheSearchDoesNotOfferTheDeckCommander()
    {
        var (harness, main) = await KrenkoDeckAsync();
        harness.Search.Catalog.Add(Cards.Card("Krenko, Tin Street Kingpin", "R", "Legendary Creature — Goblin"));

        main.CardSearch.Query = "krenko";
        harness.Time.Advance(CardSearchViewModel.DebounceDelay);
        await main.CardSearch.CurrentSearch;

        Assert.Equal(["Krenko, Tin Street Kingpin"], main.CardSearch.Results.Select(result => result.Name));
    }

    private static async Task<(UiHarness Harness, MainWindowViewModel Main)> KrenkoDeckAsync()
    {
        var harness = new UiHarness();
        harness.Printings.Add(Cards.Krenko, "M13", "141", new DateOnly(2012, 7, 13));
        harness.Search.Catalog.Add(Cards.Krenko);
        var main = harness.CreateMainViewModel();
        await harness.Session.CreateDeckAsync("Goblins", Cards.Krenko, null);
        return (harness, main);
    }
}
