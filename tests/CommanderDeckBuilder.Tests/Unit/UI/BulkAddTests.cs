using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The "Bulk add…" dialog fills the zone being shown from a pasted list (round 6, R3).
public sealed class BulkAddTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");
    private static readonly CardSearchResult Bolt = Cards.Card("Lightning Bolt", "R", "Instant");

    [Fact]
    public async Task BulkAddOpensOnTheZoneBeingShown()
    {
        var (_, main, dialogs) = await OpenAsync();
        main.Zones.SelectedTab = DeckZonesViewModelTests.Tab(main, DeckZone.Sideboard);

        main.BulkAddCommand.Execute(null);

        Assert.Equal(DeckZone.Sideboard, Assert.Single(dialogs).Zone);
    }

    [Fact]
    public async Task AddingAPastedListFillsTheZoneSavesAndCloses()
    {
        var (harness, main, dialogs) = await OpenAsync();
        main.BulkAddCommand.Execute(null);
        var dialog = Assert.Single(dialogs);
        var done = false;
        dialog.Done += (_, _) => done = true;
        dialog.Text = "1 Sol Ring\n1 Lightning Bolt";

        await dialog.AddCommand.ExecuteAsync(null);

        Assert.Equal(["Lightning Bolt", "Sol Ring"], DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard)
            .Where(entry => entry.Zone == DeckZone.Mainboard).Select(entry => entry.CardName).Order());
        Assert.True(done);
        Assert.True(main.HasPendingChanges);
        await harness.Session.PendingSave;
        Assert.Contains(Cards.OracleIdFor("Sol Ring"), harness.Decks.Saved[harness.Session.DeckId!.Value].Entries);
    }

    [Fact]
    public async Task SkippedLinesAreListedAndTheDialogStaysOpen()
    {
        var (_, main, dialogs) = await OpenAsync();
        main.BulkAddCommand.Execute(null);
        var dialog = Assert.Single(dialogs);
        var done = false;
        dialog.Done += (_, _) => done = true;
        dialog.Text = "1 Sol Ring\n1 Bananas";

        await dialog.AddCommand.ExecuteAsync(null);

        Assert.Equal("Added 1 card. These lines were skipped:", dialog.Summary);
        Assert.Equal(["Line 2: Unknown card: Bananas."], dialog.Problems);
        Assert.False(done);
    }

    [Fact]
    public async Task AnEmptyListAsksForAPaste()
    {
        var (_, main, dialogs) = await OpenAsync();
        main.BulkAddCommand.Execute(null);
        var dialog = Assert.Single(dialogs);

        await dialog.AddCommand.ExecuteAsync(null);

        Assert.Equal("Paste a card list first.", dialog.Summary);
    }

    [Fact]
    public void TheZoneBarOffersBulkAdd()
    {
        var buttons = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml")).Descendants(Presentation + "Button");

        Assert.Contains(buttons, button => (string?)button.Attribute("Content") == "Bulk add…" && (string?)button.Attribute("Command") == "{Binding BulkAddCommand}");
    }

    private static async Task<(UiHarness Harness, MainWindowViewModel Main, List<BulkAddViewModel> Dialogs)> OpenAsync()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.Catalog.AddPrinting(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));
        harness.Catalog.AddPrinting(Bolt, "LEA", "161", new DateOnly(1993, 8, 5));
        var dialogs = new List<BulkAddViewModel>();
        harness.Dialogs.OnBulkAdd = dialogs.Add;
        return (harness, main, dialogs);
    }
}
