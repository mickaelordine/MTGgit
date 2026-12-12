using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

public sealed class CardSearchViewModelTests
{
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");
    private static readonly CardSearchResult Counterspell = Cards.Card("Counterspell", "U", "Instant");

    [Fact]
    public async Task TypingDoesNotSearchBeforeTheDebounceElapses()
    {
        var (harness, search) = await OpenDeckAsync();

        search.Query = "sol";
        harness.Time.Advance(TimeSpan.FromMilliseconds(200));

        Assert.DoesNotContain(harness.Search.Calls, call => !call.OnlyCommanders);
    }

    [Fact]
    public async Task FastTypingRunsOneSearchWithTheLastTextAfterTheDebounce()
    {
        var (harness, search) = await OpenDeckAsync();

        search.Query = "s";
        harness.Time.Advance(TimeSpan.FromMilliseconds(100));
        search.Query = "so";
        harness.Time.Advance(TimeSpan.FromMilliseconds(100));
        search.Query = "sol";
        harness.Time.Advance(CardSearchViewModel.DebounceDelay);
        await search.CurrentSearch;

        var call = Assert.Single(harness.Search.Calls, call => !call.OnlyCommanders);
        Assert.Equal("sol", call.Query);
        Assert.Equal([SolRing], search.Results);
    }

    [Fact]
    public async Task SearchIsLimitedToTheDeckIdentity()
    {
        var (harness, search) = await OpenDeckAsync();

        await SearchAsync(harness, search, "o");

        var call = Assert.Single(harness.Search.Calls, call => !call.OnlyCommanders);
        Assert.True(call.EnforceColorIdentity);
        Assert.Equal(ColorIdentity.Parse("R"), call.Identity);
        Assert.DoesNotContain(Counterspell, search.Results);
    }

    [Fact]
    public async Task AStaleResponseNeverOverwritesTheNewerOne()
    {
        var (harness, search) = await OpenDeckAsync();
        var mindStone = Cards.Card("Mind Stone", "");
        harness.Search.Catalog.Add(mindStone);
        var slowFirst = new TaskCompletionSource();
        harness.Search.Gate = query => query == "sol" ? slowFirst.Task : Task.CompletedTask;

        search.Query = "sol";
        harness.Time.Advance(CardSearchViewModel.DebounceDelay);
        var stale = search.CurrentSearch;
        await SearchAsync(harness, search, "mind");
        slowFirst.SetResult();
        await stale;

        Assert.Equal([mindStone], search.Results);
        Assert.Equal(2, harness.Search.Calls.Count(call => !call.OnlyCommanders));
    }

    [Fact]
    public async Task ClearingTheQueryClearsResultsWithoutSearching()
    {
        var (harness, search) = await OpenDeckAsync();
        await SearchAsync(harness, search, "sol");

        search.Query = "  ";
        harness.Time.Advance(CardSearchViewModel.DebounceDelay);
        await search.CurrentSearch;

        Assert.Empty(search.Results);
        Assert.Single(harness.Search.Calls, call => !call.OnlyCommanders);
    }

    [Fact]
    public async Task AddingAResultPutsItsCheapestPrintingInTheMainboard()
    {
        var (harness, search) = await OpenDeckAsync();
        var cheapest = harness.Printings.Add(SolRing, "LEA", "270", new DateOnly(1993, 8, 5), new CardPrice(0.80m, null));
        harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4), new CardPrice(1.20m, null));

        await search.AddCommand.ExecuteAsync(SolRing);

        Assert.Equal(cheapest.ScryfallId.ToString("D"), Assert.Single(harness.Session.Deck!.Entries).SelectedPrintingScryfallId);
    }

    [Fact]
    public async Task AddingAResultPutsItsLatestPrintingInTheMainboard()
    {
        var (harness, search) = await OpenDeckAsync();
        harness.Printings.Add(SolRing, "LEA", "270", new DateOnly(1993, 8, 5));
        var latest = harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));

        await search.AddCommand.ExecuteAsync(SolRing);

        var entry = Assert.Single(harness.Session.Deck!.Entries);
        Assert.Equal(SolRing.OracleId, entry.OracleId);
        Assert.Equal(latest.ScryfallId.ToString("D"), entry.SelectedPrintingScryfallId);
        Assert.Equal(DeckZone.Mainboard, entry.Zone);
        Assert.Equal(1, entry.Quantity);
        Assert.Equal("Sol Ring", entry.CardName);
        Assert.Equal("Artifact", entry.CardTypeLine);
    }

    [Fact]
    public async Task PickingAResultClosesTheResultsAndClearsTheSearch()
    {
        var (harness, search) = await OpenDeckAsync();
        harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));
        search.Query = "sol";
        harness.Time.Advance(CardSearchViewModel.DebounceDelay);
        await search.CurrentSearch;
        Assert.NotEmpty(search.Results);

        await search.AddCommand.ExecuteAsync(SolRing);

        Assert.Empty(search.Results);
        Assert.Equal(string.Empty, search.Query);
    }

    [Fact]
    public async Task AddingTheSameCardAgainRaisesItsQuantity()
    {
        var (harness, search) = await OpenDeckAsync();
        harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));

        await search.AddCommand.ExecuteAsync(SolRing);
        await search.AddCommand.ExecuteAsync(SolRing);

        Assert.Equal(2, Assert.Single(harness.Session.Deck!.Entries).Quantity);
    }

    [Fact]
    public async Task AddingACardNotifiesTheDeckViews()
    {
        var (harness, search) = await OpenDeckAsync();
        harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));
        var notified = 0;
        harness.Session.Changed += (_, _) => notified++;

        await search.AddCommand.ExecuteAsync(SolRing);

        Assert.Equal(1, notified);
    }

    [Fact]
    public async Task ACardWithoutPrintingsIsNotAddedAndTheUserIsTold()
    {
        var (harness, search) = await OpenDeckAsync();

        await search.AddCommand.ExecuteAsync(SolRing);

        Assert.Empty(harness.Session.Deck!.Entries);
        Assert.Contains("Sol Ring", search.StatusMessage);
    }

    private static async Task<(UiHarness Harness, CardSearchViewModel Search)> OpenDeckAsync()
    {
        var harness = new UiHarness();
        harness.Search.Catalog.AddRange([SolRing, Counterspell]);
        var main = await UiHarness.WithCommanderAsync(harness, Cards.Krenko);
        return (harness, main.CardSearch);
    }

    private static async Task SearchAsync(UiHarness harness, CardSearchViewModel search, string query)
    {
        search.Query = query;
        harness.Time.Advance(CardSearchViewModel.DebounceDelay);
        await search.CurrentSearch;
    }
}
