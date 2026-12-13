using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The "Bulk edit…" dialog adds and removes cards of the zone being shown as text (round 12; Bulk add merged in, round 17).
public sealed class BulkEditTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");
    private static readonly CardSearchResult Bolt = Cards.Card("Lightning Bolt", "R", "Instant");
    private static readonly CardSearchResult Shock = Cards.Card("Shock", "R", "Instant");

    [Fact]
    public async Task BulkEditOpensOnTheZoneBeingShownWithItsCardsAsText()
    {
        var (_, main, dialogs) = await OpenAsync();
        main.Zones.SelectedTab = DeckZonesViewModelTests.Tab(main, DeckZone.Sideboard);

        main.BulkEditCommand.Execute(null);

        var dialog = Assert.Single(dialogs);
        Assert.Equal(DeckZone.Sideboard, dialog.Zone);
        Assert.Equal("1 Lightning Bolt", dialog.Text);
    }

    [Fact]
    public async Task ApplyingRemovesTheDeletedCardsSavesAndCloses()
    {
        var (harness, main, dialogs) = await OpenAsync();
        main.BulkEditCommand.Execute(null);
        var dialog = Assert.Single(dialogs);
        var done = false;
        dialog.Done += (_, _) => done = true;
        Assert.Equal("1 Sol Ring", dialog.Text);
        dialog.Text = string.Empty;

        await dialog.ApplyCommand.ExecuteAsync(null);

        Assert.DoesNotContain(harness.Session.Deck!.Entries, entry => entry.CardName == "Sol Ring");
        Assert.True(done);
        await harness.Session.PendingSave;
        Assert.DoesNotContain(Cards.OracleIdFor("Sol Ring"), harness.Decks.Saved[harness.Session.DeckId!.Value].Entries);
    }

    [Fact]
    public async Task ProblemsAreListedNothingIsRemovedAndTheDialogStaysOpen()
    {
        var (harness, main, dialogs) = await OpenAsync();
        main.BulkEditCommand.Execute(null);
        var dialog = Assert.Single(dialogs);
        var done = false;
        dialog.Done += (_, _) => done = true;
        dialog.Text = "1 Sol Rng";

        await dialog.ApplyCommand.ExecuteAsync(null);

        Assert.Equal("Nothing was changed. Fix these lines:", dialog.Summary);
        Assert.Equal(["Line 1: Unknown card: Sol Rng."], dialog.Problems);
        Assert.Contains(harness.Session.Deck!.Entries, entry => entry.CardName == "Sol Ring");
        Assert.False(done);
    }

    [Fact]
    public async Task NewLinesAndACardWrittenAgainAreAddedAndTheSummarySaysSo()
    {
        var (harness, main, dialogs) = await OpenAsync();
        harness.Catalog.AddPrinting(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));
        harness.Catalog.AddPrinting(Shock, "M19", "156", new DateOnly(2018, 7, 13));
        main.BulkEditCommand.Execute(null);
        var dialog = Assert.Single(dialogs);
        dialog.Text += "\n1 Sol Ring\n1 Shock";

        await dialog.ApplyCommand.ExecuteAsync(null);

        Assert.Equal("Added 2 cards, removed 0 cards.", dialog.Summary);
        Assert.Equal(2, harness.Session.Deck!.Entries.Single(entry => entry.CardName == "Sol Ring").Quantity);
        Assert.Contains(harness.Session.Deck.Entries, entry => entry.CardName == "Shock" && entry.Zone == DeckZone.Mainboard);
    }

    [Fact]
    public void BulkEditIsTheOnlyBulkButtonOfTheHeader()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));
        var buttons = view.Descendants(Presentation + "Button").Where(button => (string?)button.Attribute("Style") == "{StaticResource HeaderAction}");

        Assert.Single(buttons, button => ((string?)button.Attribute("Content"))?.StartsWith("Bulk", StringComparison.Ordinal) == true);
        Assert.DoesNotContain("BulkAdd", System.IO.File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml")), StringComparison.Ordinal);
        Assert.Null(typeof(MainWindowViewModel).GetProperty("BulkAddCommand"));
    }

    private static async Task<(UiHarness Harness, MainWindowViewModel Main, List<BulkEditViewModel> Dialogs)> OpenAsync()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.Session.Edit(deck =>
        {
            deck.AddCard(SolRing.OracleId, "sol-ring", DeckZone.Mainboard, oracleCard: OracleCard.From(SolRing));
            deck.AddCard(Bolt.OracleId, "bolt", DeckZone.Sideboard, oracleCard: OracleCard.From(Bolt));
        });
        await harness.Session.PendingSave;
        var dialogs = new List<BulkEditViewModel>();
        harness.Dialogs.OnBulkEdit = dialogs.Add;
        return (harness, main, dialogs);
    }
}
