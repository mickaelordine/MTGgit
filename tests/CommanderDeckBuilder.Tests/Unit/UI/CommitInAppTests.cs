using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The Commit button follows the diff with HEAD and commits with a mandatory message (#8 in the app).
public sealed class CommitInAppTests
{
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");

    [Fact]
    public async Task ANewDeckStartsWithTheInitialCommitAndNothingToCommit()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();

        var history = await harness.VersionControl.GetHistoryAsync(harness.Session.DeckId!.Value);

        Assert.Equal("Initial deck creation", Assert.Single(history).Message);
        Assert.False(harness.Session.HasUncommittedChanges);
        Assert.False(main.CommitCommand.CanExecute(null));
    }

    [Fact]
    public async Task AChangeEnablesCommitAndUndoingItDisablesItAgain()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();

        DeckZonesViewModelTests.Add(harness, SolRing);
        Assert.True(main.HasPendingChanges);
        Assert.True(main.CommitCommand.CanExecute(null));

        var printing = harness.Session.Deck!.Entries.Single(entry => entry.CardName == "Sol Ring").SelectedPrintingScryfallId;
        harness.Session.Edit(deck => deck.RemoveCard(printing));
        Assert.False(main.HasPendingChanges);
        Assert.False(main.CommitCommand.CanExecute(null));
    }

    [Fact]
    public async Task CommitAsksForAMessageAndRecordsTheDeck()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, SolRing);
        string? asked = null;
        harness.Dialogs.OnAskText = (title, _) => { asked = title; return "Add ramp"; };

        await main.CommitCommand.ExecuteAsync(null);

        Assert.Equal("Commit message", asked);
        var history = await harness.VersionControl.GetHistoryAsync(harness.Session.DeckId!.Value);
        Assert.Equal(["Add ramp", "Initial deck creation"], history.Select(commit => commit.Message));
        Assert.False(main.HasPendingChanges);
        Assert.Null(main.CommitError);
        await harness.Session.PendingSave;
        Assert.False(harness.Decks.Saved[harness.Session.DeckId!.Value].Deck.IsDirty);
    }

    [Fact]
    public async Task ABlankMessageIsRefusedAndExplained()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, SolRing);
        harness.Dialogs.OnAskText = (_, _) => "   ";

        await main.CommitCommand.ExecuteAsync(null);

        Assert.Equal("A commit needs a message.", main.CommitError);
        Assert.Single(await harness.VersionControl.GetHistoryAsync(harness.Session.DeckId!.Value));
        Assert.True(main.HasPendingChanges);
    }

    [Fact]
    public async Task CancellingTheMessageCommitsNothing()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, SolRing);

        await main.CommitCommand.ExecuteAsync(null);

        Assert.Single(await harness.VersionControl.GetHistoryAsync(harness.Session.DeckId!.Value));
        Assert.Null(main.CommitError);
    }

    [Fact]
    public async Task ADeckSavedBeforeVersionControlGetsItsInitialCommitWhenOpened()
    {
        var harness = new UiHarness();
        var id = Guid.NewGuid();
        var deck = Deck.Create(new DeckCommander(Cards.Krenko.Name, ColorIdentity.Parse("R")));
        await harness.Decks.SaveAsync(id, "Old deck", deck);

        await harness.Session.OpenAsync((await harness.Decks.LoadAsync(id))!);

        Assert.Equal("Initial deck creation", Assert.Single(await harness.VersionControl.GetHistoryAsync(id)).Message);
        Assert.False(harness.Session.HasUncommittedChanges);
    }

    [Fact]
    public async Task AnImportedDeckStartsWithTheInitialCommit()
    {
        var harness = new UiHarness();
        var deck = Deck.Create(new DeckCommander(Cards.Krenko.Name, ColorIdentity.Parse("R")));

        await harness.Session.ImportDeckAsync("Imported", deck);

        Assert.Single(await harness.VersionControl.GetHistoryAsync(harness.Session.DeckId!.Value));
    }
}
