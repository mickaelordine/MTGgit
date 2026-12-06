using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

public sealed class PrintingSelectorTests
{
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");

    [Fact]
    public async Task SelectorListsEveryPrintingWithTheCurrentOnePreselected()
    {
        var (harness, main, entry, printings) = await DeckWithSolRingAsync();
        PrintingSelectorViewModel? shown = null;
        harness.Dialogs.OnPrintingSelector = selector => { shown = selector; return false; };

        await main.Zones.ChangePrintingCommand.ExecuteAsync(entry);

        Assert.NotNull(shown);
        Assert.Equal(printings.Select(printing => printing.ScryfallId), shown.Options.Select(option => option.Printing.ScryfallId));
        Assert.Equal(printings[1].ScryfallId, shown.SelectedOption!.Printing.ScryfallId);
        Assert.Equal("Sol Ring", shown.CardName);
    }

    [Fact]
    public async Task EveryOptionShowsItsImageFromTheCache()
    {
        var (harness, main, entry, printings) = await DeckWithSolRingAsync();
        PrintingSelectorViewModel? shown = null;
        harness.Dialogs.OnPrintingSelector = selector => { shown = selector; return false; };

        await main.Zones.ChangePrintingCommand.ExecuteAsync(entry);
        await shown!.ImagesLoaded;

        Assert.Equal(
            printings.Select(printing => FakeImageCacheService.PathFor(printing.ScryfallId)),
            shown.Options.Select(option => option.ImagePath));
    }

    [Fact]
    public async Task ConfirmingAnotherPrintingSwitchesTheEntry()
    {
        var (harness, main, entry, printings) = await DeckWithSolRingAsync();
        harness.Dialogs.OnPrintingSelector = selector =>
        {
            selector.SelectedOption = selector.Options[0];
            return true;
        };
        var notified = 0;
        harness.Session.Changed += (_, _) => notified++;

        await main.Zones.ChangePrintingCommand.ExecuteAsync(entry);

        var switched = Assert.Single(harness.Session.Deck!.Entries);
        Assert.Equal(printings[0].ScryfallId.ToString("D"), switched.SelectedPrintingScryfallId);
        Assert.Equal(1, notified);
    }

    [Fact]
    public async Task CancellingKeepsThePrinting()
    {
        var (harness, main, entry, printings) = await DeckWithSolRingAsync();
        harness.Dialogs.OnPrintingSelector = selector =>
        {
            selector.SelectedOption = selector.Options[0];
            return false;
        };

        await main.Zones.ChangePrintingCommand.ExecuteAsync(entry);

        Assert.Equal(printings[1].ScryfallId.ToString("D"), Assert.Single(harness.Session.Deck!.Entries).SelectedPrintingScryfallId);
    }

    [Fact]
    public async Task ConfirmingTheSamePrintingChangesNothing()
    {
        var (harness, main, entry, _) = await DeckWithSolRingAsync();
        harness.Dialogs.OnPrintingSelector = _ => true;
        var notified = 0;
        harness.Session.Changed += (_, _) => notified++;

        await main.Zones.ChangePrintingCommand.ExecuteAsync(entry);

        Assert.Equal(0, notified);
    }

    [Fact]
    public async Task AnImageThatFailsToDownloadLeavesItsOptionWithoutPicture()
    {
        var (harness, main, entry, _) = await DeckWithSolRingAsync();
        harness.ImageCache.Fails = true;
        PrintingSelectorViewModel? shown = null;
        harness.Dialogs.OnPrintingSelector = selector => { shown = selector; return false; };

        await main.Zones.ChangePrintingCommand.ExecuteAsync(entry);
        await shown!.ImagesLoaded;

        Assert.All(shown.Options, option => Assert.Null(option.ImagePath));
    }

    [Fact]
    public void ThePrintingSelectorWindowLoadsItsXaml()
    {
        Sta.Run(() =>
        {
            var window = new PrintingSelectorWindow();

            Assert.NotNull(window.Content);
        });
    }

    private static async Task<(UiHarness, MainWindowViewModel, DeckCardEntry, IReadOnlyList<CardPrinting>)> DeckWithSolRingAsync()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.Printings.Add(SolRing, "LEA", "270", new DateOnly(1993, 8, 5));
        harness.Printings.Add(SolRing, "C21", "263", new DateOnly(2021, 4, 23));
        harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));
        var printings = await harness.Printings.GetPrintingsForCardAsync(Guid.Parse(SolRing.OracleId));
        harness.Session.AddToMainboard(SolRing, printings[1]);
        var entry = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single();
        return (harness, main, entry, printings);
    }
}
