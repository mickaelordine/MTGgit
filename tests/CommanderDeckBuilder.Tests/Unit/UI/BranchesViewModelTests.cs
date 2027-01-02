using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The Branches dialog: create, switch, compare, merge with choices, delete.
public sealed class BranchesViewModelTests
{
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");
    private static readonly CardSearchResult Bolt = Cards.Card("Lightning Bolt", "R", "Instant");

    private readonly UiHarness _harness = new();

    [Fact]
    public async Task ANewBranchBecomesTheCurrentOneEverywhere()
    {
        var (main, branches) = await OpenAsync();
        Assert.Equal("main", main.CurrentBranch);

        await CreateAsync(branches, "budget");

        Assert.Equal(("budget", "budget"), (main.CurrentBranch, branches.SelectedBranch!.Name));
        Assert.Equal([("main", false), ("budget", true)], branches.Branches.Select(row => (row.Name, row.IsCurrent)));
        var history = _harness.CreateHistory();
        Assert.Equal("Reset 'budget' to this Commit (Hard)", history.HardResetText);
    }

    [Fact]
    public async Task ARefusedNameIsExplained()
    {
        var (main, branches) = await OpenAsync();

        await CreateAsync(branches, "Main");

        Assert.Equal("There is already a branch \"main\".", branches.Error);
        Assert.Equal("main", main.CurrentBranch);
    }

    [Fact]
    public async Task TheSelectedBranchIsComparedWithTheOpenDeck()
    {
        var (_, branches) = await OpenAsync();
        await CreateAsync(branches, "budget");
        await CommitCardAsync(SolRing, "Add ring");
        await branches.RefreshAsync("main");

        Assert.Equal((DiffSign.Removed, "Sol Ring ×1"), (branches.DiffRows.Single().Sign, branches.DiffRows.Single().Text));
        await branches.SwitchCommand.ExecuteAsync(null);
        Assert.Empty(branches.DiffRows);
        branches.SelectedBranch = branches.Branches.Single(row => row.Name == "budget");
        Assert.Equal((DiffSign.Added, "Sol Ring ×1"), (branches.DiffRows.Single().Sign, branches.DiffRows.Single().Text));
        Assert.Contains("1 to merge", branches.SelectedBranch.Summary);
    }

    [Fact]
    public async Task SwitchingChangesTheDeckAndItsPendingChanges()
    {
        var (main, branches) = await OpenAsync();
        DeckZonesViewModelTests.Add(_harness, SolRing);
        await CreateAsync(branches, "budget");
        Assert.True(main.HasPendingChanges);

        await SelectAsync(branches, "main");

        Assert.False(main.HasPendingChanges);
        Assert.DoesNotContain(_harness.Session.Deck!.Entries, entry => entry.CardName == "Sol Ring");
        Assert.Contains("uncommitted changes", branches.Branches.Single(row => row.Name == "budget").Summary);
        Assert.False(branches.SwitchCommand.CanExecute(null)); // already there
    }

    [Fact]
    public async Task AReopenedDeckIsOnTheBranchItWasLeftOn()
    {
        var (main, branches) = await OpenAsync();
        await CreateAsync(branches, "budget");
        var (id, deck) = (_harness.Session.DeckId!.Value, _harness.Session.Deck!);

        _harness.Session.Close();
        Assert.Null(main.CurrentBranch);
        await _harness.Session.OpenAsync(new SavedDeck(id, "Goblins", deck));

        Assert.Equal("budget", main.CurrentBranch);
    }

    [Fact]
    public async Task AMergeWithoutConflictsAsksNothing()
    {
        var (_, branches) = await OpenAsync();
        await CreateAsync(branches, "budget");
        await CommitCardAsync(SolRing, "Add ring");
        await SelectAsync(branches, "main");
        branches.SelectedBranch = branches.Branches.Single(row => row.Name == "budget");

        await branches.MergeCommand.ExecuteAsync(null);

        Assert.Null(branches.Error);
        Assert.Contains(_harness.Session.Deck!.Entries, entry => entry.CardName == "Sol Ring");
        Assert.False(_harness.Session.HasUncommittedChanges);
        Assert.False(branches.MergeCommand.CanExecute(null)); // nothing left to merge
    }

    [Theory]
    [InlineData(false, false, 2)]
    [InlineData(true, false, 2)]
    [InlineData(true, true, 3)]
    public async Task ConflictsAreChosenOrTheMergeIsCancelled(bool confirmed, bool takeTheirs, int copies)
    {
        var (_, branches) = await OpenAsync();
        await CommitCardAsync(Bolt, "Add bolt");
        await CreateAsync(branches, "budget");
        await CommitCardAsync(Bolt, "More bolts", 2);
        await SelectAsync(branches, "main");
        await CommitCardAsync(Bolt, "One more bolt");
        await branches.RefreshAsync("budget");
        _harness.Dialogs.OnMerge = merge =>
        {
            var choice = Assert.Single(merge.Choices);
            Assert.Equal(("main: 2 in Mainboard", "budget: 3 in Mainboard", true), (choice.OursText, choice.TheirsText, choice.KeepOurs));
            choice.TakeTheirs = takeTheirs;
            return confirmed;
        };
        var head = _harness.Session.Head;

        await branches.MergeCommand.ExecuteAsync(null);

        Assert.Equal(copies, _harness.Session.Deck!.Entries.Single(entry => entry.CardName == "Lightning Bolt").Quantity);
        Assert.Equal(confirmed, _harness.Session.Head != head);
    }

    [Fact]
    public async Task MergingWithUncommittedChangesIsRefused()
    {
        var (_, branches) = await OpenAsync();
        await CreateAsync(branches, "budget");
        await CommitCardAsync(SolRing, "Add ring");
        await SelectAsync(branches, "main");
        DeckZonesViewModelTests.Add(_harness, Bolt);
        branches.SelectedBranch = branches.Branches.Single(row => row.Name == "budget");

        await branches.MergeCommand.ExecuteAsync(null);

        Assert.Equal("Commit your changes before merging a branch.", branches.Error);
    }

    [Fact]
    public async Task DeletingABranchTellsWhatIsLost()
    {
        var (_, branches) = await OpenAsync();
        await CreateAsync(branches, "budget");
        await CommitCardAsync(SolRing, "Add ring");
        Assert.False(branches.DeleteCommand.CanExecute(null)); // the current one
        await SelectAsync(branches, "main");
        Assert.False(branches.DeleteCommand.CanExecute(null));
        branches.SelectedBranch = branches.Branches.Single(row => row.Name == "budget");
        string? warning = null;
        _harness.Dialogs.OnConfirm = (_, message) => { warning = message; return true; };

        await branches.DeleteCommand.ExecuteAsync(null);

        Assert.Equal("Delete the branch \"budget\"? It has 1 commit not in \"main\".", warning);
        Assert.Equal(["main"], branches.Branches.Select(row => row.Name));
    }

    private async Task<(MainWindowViewModel Main, BranchesViewModel Branches)> OpenAsync()
    {
        var main = await UiHarness.WithCommanderAsync(_harness, Cards.Card("Krenko, Mob Boss", "R"));
        var branches = _harness.CreateBranches();
        await branches.RefreshAsync();
        return (main, branches);
    }

    private Task CreateAsync(BranchesViewModel branches, string name)
    {
        _harness.Dialogs.OnAskText = (_, _) => name;
        return branches.CreateCommand.ExecuteAsync(null);
    }

    private static Task SelectAsync(BranchesViewModel branches, string name)
    {
        branches.SelectedBranch = branches.Branches.Single(row => row.Name == name);
        return branches.SwitchCommand.ExecuteAsync(null);
    }

    private async Task CommitCardAsync(CardSearchResult card, string message, int copies = 1)
    {
        for (var copy = 0; copy < copies; copy++)
        {
            DeckZonesViewModelTests.Add(_harness, card);
        }

        await _harness.Session.CommitAsync(message);
    }
}
