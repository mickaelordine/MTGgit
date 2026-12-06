using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

public sealed class DeckAutoSaveTests
{
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");

    [Fact]
    public async Task ChoosingTheCommanderSavesTheNewDeckUnderItsName()
    {
        var harness = new UiHarness();

        await UiHarness.WithCommanderAsync(harness, Cards.Atraxa);
        await harness.Session.PendingSave;

        var saved = Assert.Single(harness.Decks.Saved.Values);
        Assert.Equal(harness.Session.DeckId, saved.Id);
        Assert.Equal(Cards.Atraxa.Name, saved.Name);
    }

    [Fact]
    public async Task EveryCardChangeIsSaved()
    {
        var harness = new UiHarness();
        await UiHarness.WithCommanderAsync(harness, Cards.Atraxa);
        var printing = harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));

        harness.Session.AddToMainboard(SolRing, printing);
        await harness.Session.PendingSave;

        var saved = harness.Decks.Saved[harness.Session.DeckId!.Value];
        Assert.Equal([SolRing.OracleId], saved.Entries);
    }

    [Fact]
    public async Task AFailedSaveIsReportedAndTheNextSuccessfulOneClearsIt()
    {
        var harness = new UiHarness();
        harness.Decks.Fails = true;
        await UiHarness.WithCommanderAsync(harness, Cards.Atraxa);
        await harness.Session.PendingSave;

        Assert.Equal("Saving the deck failed: disk full", harness.Session.SaveError);

        harness.Decks.Fails = false;
        harness.Session.Edit(_ => { });
        await harness.Session.PendingSave;

        Assert.Null(harness.Session.SaveError);
    }

    [Fact]
    public async Task TheFooterShowsASaveFailure()
    {
        var harness = new UiHarness();
        harness.Decks.Fails = true;
        var main = await UiHarness.WithCommanderAsync(harness, Cards.Atraxa);
        var changed = new List<string?>();
        main.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        harness.Session.Edit(_ => { });
        await harness.Session.PendingSave;

        Assert.Equal("Saving the deck failed: disk full", main.SaveError);
        var window = System.Xml.Linq.XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/MainWindow.xaml"));
        Assert.Contains(window.Descendants(), element => (string?)element.Attribute("Text") == "{Binding Builder.SaveError}");
        harness.Decks.Fails = false;
        harness.Session.Edit(_ => { });
        await harness.Session.PendingSave;
        Assert.Contains(nameof(main.SaveError), changed);
        Assert.Null(main.SaveError);
    }
}
