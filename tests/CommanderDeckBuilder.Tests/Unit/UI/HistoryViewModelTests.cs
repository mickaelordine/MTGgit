using System.Globalization;
using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The History window: commit graph, diff inspector, rollbacks, single-card restore, printing preview (#10).
public sealed class HistoryViewModelTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");
    private static readonly CardSearchResult Bolt = Cards.Card("Lightning Bolt", "R", "Instant");

    // ---- Slice 1: commit graph list ----

    [Fact]
    public async Task CommitsAreListedNewestFirstWithTheMainBadgeOnHeadOnly()
    {
        var (harness, _) = await TwoCommitsAsync();

        var history = await OpenHistoryAsync(harness);

        Assert.Equal(["Add bolt", "Add ramp", "Initial deck creation"], history.Rows.Select(row => row.Message));
        Assert.Equal([true, false, false], history.Rows.Select(row => row.IsHead));
        Assert.All(history.Rows, row => Assert.False(row.IsUncommitted));
        Assert.Equal((true, false), (history.Rows[0].IsFirst, history.Rows[0].IsLast));
        Assert.Equal((false, true), (history.Rows[2].IsFirst, history.Rows[2].IsLast));
        Assert.Same(history.Rows[0], history.SelectedRow);
    }

    [Fact]
    public async Task ARowShowsTheShortIdAndTheLocalDate()
    {
        var (harness, _) = await TwoCommitsAsync();
        var head = harness.Session.Head!;

        var row = (await OpenHistoryAsync(harness)).Rows[0];

        Assert.Equal(head.Id[..7], row.ShortId);
        Assert.Equal(head.TimestampUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), row.Date);
    }

    [Fact]
    public async Task UncommittedChangesGetTheirOwnRowOnTop()
    {
        var (harness, _) = await TwoCommitsAsync();
        harness.Session.Edit(deck => deck.MoveCard(PrintingOf(harness, SolRing), DeckZone.Considering));

        var history = await OpenHistoryAsync(harness);

        var top = history.Rows[0];
        Assert.Equal((true, "Uncommitted changes", false, true), (top.IsUncommitted, top.Message, top.IsHead, top.IsFirst));
        Assert.True(history.Rows[1].IsHead);
        Assert.Equal(4, history.Rows.Count);
    }

    [Fact]
    public void TheHistoryWindowDrawsTheGraphAndTheBadge()
    {
        var window = Xaml("HistoryView.xaml");

        Assert.Contains(window.Descendants(Presentation + "Ellipse"), ellipse => (string?)ellipse.Attribute("StrokeDashArray") is not null);
        Assert.Contains(window.Descendants(Presentation + "TextBlock"), text => (string?)text.Attribute("Text") == "main");
        Assert.Contains(window.Descendants(), element => ((string?)element.Attribute("Visibility"))?.Contains("IsHead") == true);
    }

    [Fact]
    public void TheHistoryViewLoadsItsXaml()
    {
        Sta.Run(() =>
        {
            var window = new HistoryView();

            Assert.NotNull(window.Content);
        });
    }

    [Fact]
    public void TheCommitNodeIsHiddenByATriggerNotByAFailingBinding()
    {
        var ellipses = Xaml("HistoryView.xaml").Descendants(Presentation + "Ellipse");

        Assert.DoesNotContain(ellipses, ellipse => ((string?)ellipse.Attribute("Visibility"))?.Contains("{Binding Commit") == true);
    }

    [Fact]
    public async Task TheBuilderFooterOpensTheHistory()
    {
        var (harness, main) = await TwoCommitsAsync();
        HistoryViewModel? shown = null;
        harness.Dialogs.OnHistory = history => shown = history;

        await main.ShowHistoryCommand.ExecuteAsync(null);

        Assert.NotNull(shown);
        Assert.Equal(3, shown!.Rows.Count);
        Assert.Contains(Xaml("MainWindow.xaml").Descendants(Presentation + "Button"), button => (string?)button.Attribute("Command") == "{Binding Builder.ShowHistoryCommand}");
    }

    // ---- Slice 2: diff inspector ----

    [Fact]
    public async Task ACommitShowsWhatItChangedComparedWithItsParent()
    {
        var (harness, _) = await TwoCommitsAsync();
        var history = await OpenHistoryAsync(harness);

        await SelectAsync(history, history.Rows[1]); // "Add ramp"

        var row = Assert.Single(history.DiffRows);
        Assert.Equal((DiffSign.Added, "+", "Sol Ring ×1 (Mainboard)"), (row.Sign, row.Symbol, row.Text));
    }

    [Fact]
    public async Task TheInitialCommitShowsEveryCardAsAdded()
    {
        var (harness, _) = await TwoCommitsAsync();
        var history = await OpenHistoryAsync(harness);

        await SelectAsync(history, history.Rows[2]);

        Assert.All(history.DiffRows, row => Assert.Equal(DiffSign.Added, row.Sign));
    }

    [Fact]
    public async Task TheWorkingCopyModeComparesTheSelectedCommitWithTheCurrentDeck()
    {
        var (harness, _) = await TwoCommitsAsync();
        var history = await OpenHistoryAsync(harness);
        await SelectAsync(history, history.Rows[1]); // "Add ramp": no bolt yet

        history.CompareWithWorkingCopy = true;
        await history.PendingDiff;

        var row = Assert.Single(history.DiffRows);
        Assert.Equal((DiffSign.Added, "Lightning Bolt ×1 (Mainboard)"), (row.Sign, row.Text));
    }

    [Fact]
    public async Task TheUncommittedRowShowsHeadAgainstTheWorkingCopy()
    {
        var (harness, _) = await TwoCommitsAsync();
        var ring = PrintingOf(harness, SolRing);
        harness.Session.Edit(deck =>
        {
            deck.AddCopies(PrintingOf(harness, Bolt), 2);
            deck.RemoveCard(ring);
        });

        var history = await OpenHistoryAsync(harness);

        Assert.True(history.SelectedRow!.IsUncommitted);
        Assert.Equal(
            [(DiffSign.Added, "Lightning Bolt 1 → 3 (Mainboard)"), (DiffSign.Removed, "Sol Ring ×1 (Mainboard)")],
            history.DiffRows.Select(row => (row.Sign, row.Text)).Order());
        Assert.Equal("−", history.DiffRows.Single(row => row.Sign == DiffSign.Removed).Symbol);
    }

    [Fact]
    public async Task MovesPrintingSwitchesAndTagsAreChanges()
    {
        var (harness, _) = await TwoCommitsAsync();
        var lea = harness.Printings.Add(SolRing, "LEA", "270", new DateOnly(1993, 8, 5));
        var ring = PrintingOf(harness, SolRing);
        harness.Session.Edit(deck =>
        {
            deck.MoveCard(PrintingOf(harness, Bolt), DeckZone.Sideboard);
            deck.ChangePrinting(ring, lea.ScryfallId.ToString("D"));
            deck.AddTag(lea.ScryfallId.ToString("D"), "#ramp");
        });

        var history = await OpenHistoryAsync(harness);

        Assert.All(history.DiffRows, row => Assert.Equal((DiffSign.Changed, "~"), (row.Sign, row.Symbol)));
        Assert.Equal(
            ["Lightning Bolt: Mainboard → Sideboard", "Sol Ring: +#ramp", "Sol Ring: [TST] → [LEA]"],
            history.DiffRows.Select(row => row.Text).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TheDiffSignsUseThemeColors()
    {
        var window = Xaml("HistoryView.xaml");
        var setters = window.Descendants(Presentation + "DataTrigger").Select(trigger => (
            Value: (string?)trigger.Attribute("Value"),
            Brush: (string?)trigger.Descendants(Presentation + "Setter").First().Attribute("Value")));

        Assert.Contains(("Added", "{DynamicResource AddedBrush}"), setters);
        Assert.Contains(("Removed", "{DynamicResource ViolationBrush}"), setters);
        Assert.Contains(("Changed", "{DynamicResource WarningBrush}"), setters);
        Assert.Contains("AddedBrush", BaseThemeService.ResourceKeys);
    }

    // ---- Slice 3: rollback from the context menu ----

    [Fact]
    public async Task RestoringACommitPutsItIntoTheWorkingCopyAndLightsCommit()
    {
        var (harness, main) = await TwoCommitsAsync();
        var history = await OpenHistoryAsync(harness);

        await history.RestoreToWorkingCopyCommand.ExecuteAsync(history.Rows[2]);

        Assert.DoesNotContain(harness.Session.Deck!.Entries, entry => entry.CardName is "Sol Ring" or "Lightning Bolt");
        Assert.True(main.HasPendingChanges);
        Assert.Equal(4, history.Rows.Count); // the uncommitted row appeared, nothing was deleted
        Assert.True(history.Rows[0].IsUncommitted);
    }

    [Fact]
    public async Task AHardResetAsksFirstAndThenDeletesTheNewerCommits()
    {
        var (harness, main) = await TwoCommitsAsync();
        var history = await OpenHistoryAsync(harness);
        string? warning = null;
        harness.Dialogs.OnConfirm = (_, message) => { warning = message; return true; };

        await history.HardResetCommand.ExecuteAsync(history.Rows[1]);

        Assert.Equal("Reset 'main' to \"Add ramp\"? The 1 newer commit and every uncommitted change will be lost.", warning);
        Assert.Equal(["Add ramp", "Initial deck creation"], history.Rows.Select(row => row.Message));
        Assert.True(history.Rows[0].IsHead);
        Assert.DoesNotContain(harness.Session.Deck!.Entries, entry => entry.CardName == "Lightning Bolt");
        Assert.False(main.HasPendingChanges);
    }

    [Fact]
    public async Task ARefusedHardResetChangesNothing()
    {
        var (harness, _) = await TwoCommitsAsync();
        var history = await OpenHistoryAsync(harness);

        await history.HardResetCommand.ExecuteAsync(history.Rows[2]);

        Assert.Equal(3, history.Rows.Count);
        Assert.Contains(harness.Session.Deck!.Entries, entry => entry.CardName == "Lightning Bolt");
    }

    // ---- Round 6, R9: delete a commit ----

    [Fact]
    public async Task DeleteCommitAsksFirstThenRemovesTheCommit()
    {
        var (harness, main) = await TwoCommitsAsync();
        var history = await OpenHistoryAsync(harness);
        string? warning = null;
        harness.Dialogs.OnConfirm = (_, message) => { warning = message; return true; };

        await history.DeleteCommitCommand.ExecuteAsync(history.Rows[1]);

        Assert.Equal("Delete the commit \"Add ramp\"? Its changes stay in the deck and are shown with the next commit.", warning);
        Assert.Equal(["Add bolt", "Initial deck creation"], history.Rows.Select(row => row.Message));
        Assert.Contains(harness.Session.Deck!.Entries, entry => entry.CardName == "Sol Ring");
        Assert.False(main.HasPendingChanges);
    }

    [Fact]
    public async Task DeletingHeadLeavesItsChangesUncommitted()
    {
        var (harness, main) = await TwoCommitsAsync();
        var history = await OpenHistoryAsync(harness);
        harness.Dialogs.OnConfirm = (_, _) => true;

        await history.DeleteCommitCommand.ExecuteAsync(history.Rows[0]);

        Assert.Equal(["Uncommitted changes", "Add ramp", "Initial deck creation"], history.Rows.Select(row => row.Message));
        Assert.True(history.Rows[1].IsHead);
        Assert.Contains(harness.Session.Deck!.Entries, entry => entry.CardName == "Lightning Bolt");
        Assert.True(main.HasPendingChanges);
    }

    [Fact]
    public async Task ARefusedDeleteChangesNothing()
    {
        var (harness, _) = await TwoCommitsAsync();
        var history = await OpenHistoryAsync(harness);

        await history.DeleteCommitCommand.ExecuteAsync(history.Rows[1]);

        Assert.Equal(3, history.Rows.Count);
    }

    [Fact]
    public async Task TheInitialCommitOffersNoDelete()
    {
        var (harness, _) = await TwoCommitsAsync();
        var history = await OpenHistoryAsync(harness);

        Assert.False(history.DeleteCommitCommand.CanExecute(history.Rows[2]));
        Assert.True(history.DeleteCommitCommand.CanExecute(history.Rows[1]));
    }

    [Fact]
    public void TheRowMenuOffersDeleteCommit()
    {
        var items = Xaml("HistoryView.xaml").Descendants(Presentation + "MenuItem")
            .Select(item => ((string?)item.Attribute("Header"), (string?)item.Attribute("Command"))).ToArray();

        Assert.Contains(("Delete Commit…", "{Binding DeleteCommitCommand}"), items);
    }

    [Fact]
    public void TheRowContextMenuOffersBothRollbacks()
    {
        var items = Xaml("HistoryView.xaml").Descendants(Presentation + "MenuItem")
            .Select(item => ((string?)item.Attribute("Header"), (string?)item.Attribute("Command"))).ToArray();

        Assert.Contains(("Checkout / Restore to Working Copy", "{Binding RestoreToWorkingCopyCommand}"), items);
        Assert.Contains(("Reset 'main' to this Commit (Hard)", "{Binding HardResetCommand}"), items);
    }

    // ---- Slice 4: restore / discard a single card ----

    [Fact]
    public async Task RestoreCardBringsOneCardBackToTheSelectedCommit()
    {
        var (harness, main) = await TwoCommitsAsync();
        var history = await OpenHistoryAsync(harness);
        await SelectAsync(history, history.Rows[1]);
        history.CompareWithWorkingCopy = true;
        await history.PendingDiff;
        Assert.Equal("Restore Card", history.DiffRows.Single().RestoreLabel);

        await history.RestoreCardCommand.ExecuteAsync(history.DiffRows.Single());

        Assert.DoesNotContain(harness.Session.Deck!.Entries, entry => entry.CardName == "Lightning Bolt");
        Assert.Contains(harness.Session.Deck!.Entries, entry => entry.CardName == "Sol Ring");
        Assert.True(main.HasPendingChanges);
    }

    [Fact]
    public async Task DiscardChangeOnTheUncommittedRowGoesBackToHead()
    {
        var (harness, main) = await TwoCommitsAsync();
        harness.Session.Edit(deck => deck.RemoveCard(PrintingOf(harness, SolRing)));
        var history = await OpenHistoryAsync(harness);
        Assert.Equal("Discard Change", history.DiffRows.Single().RestoreLabel);

        await history.RestoreCardCommand.ExecuteAsync(history.DiffRows.Single());

        Assert.Contains(harness.Session.Deck!.Entries, entry => entry.CardName == "Sol Ring");
        Assert.False(main.HasPendingChanges);
        Assert.DoesNotContain(history.Rows, row => row.IsUncommitted);
    }

    [Fact]
    public async Task RestoreCardBringsBackACardTheSelectedCommitRemoved()
    {
        var (harness, _) = await TwoCommitsAsync();
        harness.Session.Edit(deck => deck.RemoveCard(PrintingOf(harness, Bolt)));
        await harness.Session.CommitAsync("Cut bolt");
        var history = await OpenHistoryAsync(harness); // HEAD, compared with its parent: the default view

        await history.RestoreCardCommand.ExecuteAsync(history.DiffRows.Single());

        Assert.Contains(harness.Session.Deck!.Entries, entry => entry.CardName == "Lightning Bolt");
    }

    [Fact]
    public async Task TheLastCommitsOwnChangeCanBeUndone()
    {
        var (harness, _) = await TwoCommitsAsync();
        var history = await OpenHistoryAsync(harness);
        var row = history.DiffRows.Single();
        Assert.Equal("Undo Change", row.RestoreLabel);
        Assert.True(history.RestoreCardCommand.CanExecute(row));

        await history.RestoreCardCommand.ExecuteAsync(row);

        Assert.DoesNotContain(harness.Session.Deck!.Entries, entry => entry.CardName == "Lightning Bolt");
        Assert.Contains(harness.Session.Deck!.Entries, entry => entry.CardName == "Sol Ring");
    }

    [Fact]
    public async Task ACardAddedByAnOldCommitAndRemovedSinceIsRestoredFromThatCommit()
    {
        var (harness, _) = await TwoCommitsAsync();
        harness.Session.Edit(deck => deck.RemoveCard(PrintingOf(harness, SolRing)));
        var history = await OpenHistoryAsync(harness);
        await SelectAsync(history, history.Rows.Single(row => row.Message == "Add ramp"));
        Assert.Equal("Restore Card", history.DiffRows.Single().RestoreLabel);

        await history.RestoreCardCommand.ExecuteAsync(history.DiffRows.Single());

        Assert.Contains(harness.Session.Deck!.Entries, entry => entry.CardName == "Sol Ring");
    }

    [Fact]
    public async Task AChangeWithNothingToRestoreHasItsButtonOff()
    {
        var (harness, _) = await TwoCommitsAsync();
        harness.Session.Edit(deck => deck.RemoveCard(PrintingOf(harness, Bolt)));
        await harness.Session.CommitAsync("Cut bolt");
        DeckZonesViewModelTests.Add(harness, Bolt); // the deck has it again as it was before the cut
        var history = await OpenHistoryAsync(harness);
        await SelectAsync(history, history.Rows.Single(row => row.Message == "Cut bolt"));

        Assert.False(history.RestoreCardCommand.CanExecute(history.DiffRows.Single()));
    }

    [Fact]
    public async Task RestoreCardAcceptsTheDisconnectedItemOfItsRemovedButton()
    {
        var (harness, _) = await TwoCommitsAsync();
        var history = await OpenHistoryAsync(harness);

        Assert.False(history.RestoreCardCommand.CanExecute(System.Windows.Data.BindingOperations.DisconnectedSource));
    }

    [Fact]
    public void EachDiffRowHasTheRestoreButton()
    {
        var buttons = Xaml("HistoryView.xaml").Descendants(Presentation + "Button");

        Assert.Contains(buttons, button => (string?)button.Attribute("Command") == "{Binding DataContext.RestoreCardCommand, RelativeSource={RelativeSource AncestorType=local:HistoryView}}"
            && (string?)button.Attribute("Content") == "{Binding RestoreLabel}");
    }

    // ---- Slice 5: old vs new printing preview ----

    [Fact]
    public async Task HoveringAPrintingChangeShowsBothImages()
    {
        var (harness, _) = await TwoCommitsAsync();
        var tst = harness.Printings.Printings[Guid.Parse(SolRing.OracleId)].Single();
        var lea = harness.Printings.Add(SolRing, "LEA", "270", new DateOnly(1993, 8, 5));
        harness.Session.Edit(deck => deck.ChangePrinting(tst.ScryfallId.ToString("D"), lea.ScryfallId.ToString("D")));
        var history = await OpenHistoryAsync(harness);
        var row = history.DiffRows.Single();
        Assert.True(row.IsPrintingChange);

        await history.PreviewPrintingsCommand.ExecuteAsync(row);

        Assert.Equal(FakeImageCacheService.PathFor(tst.ScryfallId), row.OldImagePath);
        Assert.Equal(FakeImageCacheService.PathFor(lea.ScryfallId), row.NewImagePath);
    }

    [Fact]
    public async Task OtherRowsAndMissingPicturesShowNoPreview()
    {
        var (harness, _) = await TwoCommitsAsync();
        harness.Session.Edit(deck => deck.AddTag(PrintingOf(harness, SolRing), "#ramp"));
        var history = await OpenHistoryAsync(harness);
        var row = history.DiffRows.Single();
        harness.ImageCache.Fails = true;

        await history.PreviewPrintingsCommand.ExecuteAsync(row);

        Assert.False(row.IsPrintingChange);
        Assert.Null(row.OldImagePath);
        Assert.Empty(harness.ImageCache.Requests);
    }

    [Fact]
    public void ThePrintingPreviewShowsTheTwoImagesSideBySide()
    {
        var images = Xaml("HistoryView.xaml").Descendants(Presentation + "Image")
            .Select(image => (string?)image.Attribute("Source")).ToArray();

        Assert.Contains("{Binding OldImagePath, TargetNullValue={x:Null}}", images);
        Assert.Contains(Xaml("HistoryView.xaml").Descendants(), element =>
            element.Attributes().Any(attribute => attribute.Name.LocalName == "ToolTipService.IsEnabled" && attribute.Value == "{Binding IsPrintingChange}"));
        Assert.Contains("{Binding NewImagePath, TargetNullValue={x:Null}}", images);
    }

    // ---- Round 11: click a card of a commit to preview it ----

    [Fact]
    public async Task ClickingACardOfACommitPreviewsIt()
    {
        var (harness, _) = await TwoCommitsAsync();
        var bolt = harness.Printings.Printings[Guid.Parse(Bolt.OracleId)].Single();
        var history = await OpenHistoryAsync(harness);
        var row = history.DiffRows.Single(); // "Add bolt": + Lightning Bolt

        history.SelectedChange = row;
        await history.PendingPreview;

        Assert.Equal(FakeImageCacheService.PathFor(bolt.ScryfallId), history.PreviewImagePath);
        Assert.Equal("Lightning Bolt", history.PreviewCardName);
    }

    [Fact]
    public async Task ARemovedCardIsPreviewedInItsOldPrinting()
    {
        var (harness, _) = await TwoCommitsAsync();
        var ring = harness.Printings.Printings[Guid.Parse(SolRing.OracleId)].Single();
        harness.Session.Edit(deck => deck.RemoveCard(ring.ScryfallId.ToString("D")));
        var history = await OpenHistoryAsync(harness);

        history.SelectedChange = history.DiffRows.Single();
        await history.PendingPreview;

        Assert.Equal(FakeImageCacheService.PathFor(ring.ScryfallId), history.PreviewImagePath);
    }

    [Fact]
    public async Task APrintingSwitchIsPreviewedInItsNewPrinting()
    {
        var (harness, _) = await TwoCommitsAsync();
        var tst = harness.Printings.Printings[Guid.Parse(SolRing.OracleId)].Single();
        var lea = harness.Printings.Add(SolRing, "LEA", "270", new DateOnly(1993, 8, 5));
        harness.Session.Edit(deck => deck.ChangePrinting(tst.ScryfallId.ToString("D"), lea.ScryfallId.ToString("D")));
        var history = await OpenHistoryAsync(harness);

        history.SelectedChange = history.DiffRows.Single();
        await history.PendingPreview;

        Assert.Equal(FakeImageCacheService.PathFor(lea.ScryfallId), history.PreviewImagePath);
    }

    [Fact]
    public async Task AnotherCommitClearsThePreviewAndAMissingPictureShowsNone()
    {
        var (harness, _) = await TwoCommitsAsync();
        var history = await OpenHistoryAsync(harness);
        history.SelectedChange = history.DiffRows.Single();
        await history.PendingPreview;

        await SelectAsync(history, history.Rows[1]);
        Assert.Null(history.PreviewImagePath);

        harness.ImageCache.Fails = true;
        history.SelectedChange = history.DiffRows.Single();
        await history.PendingPreview;
        Assert.Null(history.PreviewImagePath);
        Assert.Equal("Sol Ring", history.PreviewCardName);
    }

    [Fact]
    public void TheDiffListSelectsTheChangeAndShowsItsPicture()
    {
        var view = Xaml("HistoryView.xaml");

        Assert.Contains(view.Descendants(Presentation + "ListBox"), list => (string?)list.Attribute("SelectedItem") == "{Binding SelectedChange}");
        Assert.Contains(view.Descendants(Presentation + "Image"), image => (string?)image.Attribute("Source") == "{Binding PreviewImagePath, TargetNullValue={x:Null}}");
    }

    // ---- helpers ----

    /// \brief Krenko deck with three commits: initial, "Add ramp" (Sol Ring), "Add bolt" (Lightning Bolt).
    private static async Task<(UiHarness Harness, MainWindowViewModel Main)> TwoCommitsAsync()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, SolRing);
        harness.Time.Advance(TimeSpan.FromMinutes(1));
        await harness.Session.CommitAsync("Add ramp");
        DeckZonesViewModelTests.Add(harness, Bolt);
        harness.Time.Advance(TimeSpan.FromMinutes(1));
        await harness.Session.CommitAsync("Add bolt");
        return (harness, main);
    }

    private static async Task<HistoryViewModel> OpenHistoryAsync(UiHarness harness)
    {
        var history = harness.CreateHistory();
        await history.RefreshAsync();
        return history;
    }

    private static async Task SelectAsync(HistoryViewModel history, HistoryRowViewModel row)
    {
        history.SelectedRow = row;
        await history.PendingDiff;
    }

    private static string PrintingOf(UiHarness harness, CardSearchResult card) =>
        harness.Session.Deck!.Entries.Single(entry => entry.CardName == card.Name).SelectedPrintingScryfallId;

    private static XDocument Xaml(string file) => XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/" + file));
}
