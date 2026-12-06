using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

public sealed class CardPreviewViewModelTests
{
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");
    private static readonly CardSearchResult Shock = Cards.Card("Shock", "R", "Instant");

    [Fact]
    public async Task HoveringASearchResultShowsItsLatestPrinting()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.Printings.Add(SolRing, "LEA", "270", new DateOnly(1993, 8, 5));
        var latest = harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));

        await main.Preview.ShowSearchResultCommand.ExecuteAsync(SolRing);

        Assert.Equal(FakeImageCacheService.PathFor(latest.ScryfallId), main.Preview.SelectedPrintingImagePath);
    }

    [Fact]
    public async Task HoveringADeckEntryShowsItsSelectedPrinting()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        var old = harness.Printings.Add(SolRing, "LEA", "270", new DateOnly(1993, 8, 5));
        harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));
        harness.Session.AddToMainboard(SolRing, old);
        var entry = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single();

        await main.Preview.ShowEntryCommand.ExecuteAsync(entry);

        Assert.Equal(FakeImageCacheService.PathFor(old.ScryfallId), main.Preview.SelectedPrintingImagePath);
    }

    [Fact]
    public async Task ACardWithoutAnImageClearsThePreview()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));
        await main.Preview.ShowSearchResultCommand.ExecuteAsync(SolRing);

        await main.Preview.ShowSearchResultCommand.ExecuteAsync(Shock);

        Assert.Null(main.Preview.SelectedPrintingImagePath);
    }

    [Fact]
    public async Task OnlyTheLastHoveredCardIsShownWhenLookupsFinishOutOfOrder()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));
        var shock = harness.Printings.Add(Shock, "M21", "159", new DateOnly(2020, 7, 3));
        var slowSolRing = new TaskCompletionSource();
        harness.Printings.Gate = oracleId => oracleId == Guid.Parse(SolRing.OracleId) ? slowSolRing.Task : Task.CompletedTask;

        var first = main.Preview.ShowSearchResultCommand.ExecuteAsync(SolRing);
        await main.Preview.ShowSearchResultCommand.ExecuteAsync(Shock);
        slowSolRing.SetResult();
        await first;

        Assert.Equal(FakeImageCacheService.PathFor(shock.ScryfallId), main.Preview.SelectedPrintingImagePath);
    }

    [Fact]
    public async Task AnImageDownloadFailureLeavesThePreviewEmptyWithoutCrashing()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));
        harness.ImageCache.Fails = true;

        await main.Preview.ShowSearchResultCommand.ExecuteAsync(SolRing);

        Assert.Null(main.Preview.SelectedPrintingImagePath);
    }
}
