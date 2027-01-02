using CommanderDeckBuilder.Core;
using Microsoft.Extensions.Time.Testing;

namespace CommanderDeckBuilder.Tests;

/// \brief Branches of a deck: create, switch, merge, delete.
public sealed class DeckBranchServiceTests
{
    private static readonly Guid DeckId = Guid.Parse("d0000000-0000-0000-0000-000000000001");

    private readonly InMemoryDeckHistoryStore _store = new();
    private readonly FakeTimeProvider _time = new();
    private readonly DeckVersionControlService _commits;
    private readonly DeckBranchService _branches;
    private readonly Deck _deck = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));

    /// \brief main has one commit with Ring and Bolt.
    public DeckBranchServiceTests()
    {
        _commits = new DeckVersionControlService(_store, new DeckDiffService(), _time);
        _branches = new DeckBranchService(_store, new DeckDiffService(), _time);
        Add("ring");
        Add("bolt");
        _commits.InitializeAsync(DeckId, _deck).GetAwaiter().GetResult();
    }

    [Fact]
    public async Task ADeckStartsOnMain()
    {
        var branch = Assert.Single(await _branches.ListAsync(DeckId));

        Assert.Equal(("main", true, 0), (branch.Name, branch.IsCurrent, branch.UnmergedCommits));
    }

    [Fact]
    public async Task ANewBranchTakesTheUncommittedChangesAndMainGoesBackToItsHead()
    {
        Add("shock");

        Assert.Equal("Budget", await _branches.CreateAsync(DeckId, _deck, "  Budget "));

        Assert.Equal("Budget", await _branches.GetCurrentAsync(DeckId));
        Assert.Equal(["bolt", "ring", "shock"], Cards());
        await _branches.SwitchAsync(DeckId, _deck, "main");
        Assert.Equal(["bolt", "ring"], Cards());
        await _branches.SwitchAsync(DeckId, _deck, "Budget");
        Assert.Equal(["bolt", "ring", "shock"], Cards());
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("MAIN")]
    public async Task ABranchNeedsANameOfItsOwn(string name)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _branches.CreateAsync(DeckId, _deck, name));

        Assert.Equal("main", await _branches.GetCurrentAsync(DeckId));
    }

    [Fact]
    public async Task SwitchingKeepsTheUncommittedChangesOfTheBranchLeft()
    {
        await _branches.CreateAsync(DeckId, _deck, "budget");
        await _branches.SwitchAsync(DeckId, _deck, "main");
        Add("shock");

        await _branches.SwitchAsync(DeckId, _deck, "budget");
        Assert.Equal(["bolt", "ring"], Cards());

        await _branches.SwitchAsync(DeckId, _deck, "main");
        Assert.Equal(["bolt", "ring", "shock"], Cards());
    }

    [Fact]
    public async Task CommitsGoToTheCurrentBranchOnly()
    {
        await _branches.CreateAsync(DeckId, _deck, "budget");
        Add("shock");
        await CommitAsync("Cheap burn");

        Assert.Equal(["Cheap burn", "Initial deck creation"], (await _commits.GetHistoryAsync(DeckId)).Select(commit => commit.Message));
        await _branches.SwitchAsync(DeckId, _deck, "main");
        Assert.Equal(["Initial deck creation"], (await _commits.GetHistoryAsync(DeckId)).Select(commit => commit.Message));
        Assert.Equal([("main", 0), ("budget", 1)], (await _branches.ListAsync(DeckId)).Select(branch => (branch.Name, branch.UnmergedCommits)));
    }

    [Fact]
    public async Task AMergeBringsTheChangesOfBothBranchesTogether()
    {
        await BudgetAndMainAsync(budget: () => { Add("shock"); Remove("ring"); }, main: () => Add("goblin"));

        Assert.Empty((await _branches.PlanMergeAsync(DeckId, _deck, "budget")).Conflicts);
        var merge = await _branches.MergeAsync(DeckId, _deck, "budget", []);

        Assert.Equal(["bolt", "goblin", "shock"], Cards());
        Assert.Equal(("Merge \"budget\" into \"main\"", "main"), (merge.Message, merge.Branch));
        Assert.Equal(merge.Id, (await _store.GetHeadAsync(DeckId))!.Id);
        Assert.Equal(0, (await _branches.ListAsync(DeckId)).Single(branch => branch.Name == "budget").UnmergedCommits);
        Assert.False(_deck.IsDirty);
    }

    [Theory]
    [InlineData(false, 3)]
    [InlineData(true, 2)]
    public async Task ACardChangedOnBothBranchesIsChosen(bool takeTheirs, int copies)
    {
        await BudgetAndMainAsync(budget: () => _deck.AddCopies("p-bolt", 1), main: () => _deck.AddCopies("p-bolt", 2));

        var conflict = Assert.Single((await _branches.PlanMergeAsync(DeckId, _deck, "budget")).Conflicts);
        Assert.Equal(("bolt", 3, 2), (conflict.CardName, conflict.Ours.Single().Quantity, conflict.Theirs.Single().Quantity));

        await _branches.MergeAsync(DeckId, _deck, "budget", takeTheirs ? [conflict.OracleId] : []);
        Assert.Equal(copies, _deck.Entries.Single(entry => entry.OracleId == "bolt").Quantity);
    }

    [Fact]
    public async Task TheSameChangeOnBothBranchesIsNoConflict()
    {
        await BudgetAndMainAsync(budget: () => { Remove("ring"); Add("shock"); }, main: () => Remove("ring"));

        Assert.Empty((await _branches.PlanMergeAsync(DeckId, _deck, "budget")).Conflicts);
        await _branches.MergeAsync(DeckId, _deck, "budget", []);
        Assert.Equal(["bolt", "shock"], Cards());
    }

    [Fact]
    public async Task ASecondMergeOnlyLooksAtWhatCameAfterTheFirst()
    {
        await BudgetAndMainAsync(budget: () => _deck.AddCopies("p-bolt", 1), main: () => _deck.AddCopies("p-bolt", 2));
        await _branches.MergeAsync(DeckId, _deck, "budget", []);
        await _branches.SwitchAsync(DeckId, _deck, "budget");
        Add("shock");
        await CommitAsync("More burn");
        await _branches.SwitchAsync(DeckId, _deck, "main");

        Assert.Empty((await _branches.PlanMergeAsync(DeckId, _deck, "budget")).Conflicts);
        await _branches.MergeAsync(DeckId, _deck, "budget", []);
        Assert.Equal(3, _deck.Entries.Single(entry => entry.OracleId == "bolt").Quantity);
        Assert.Contains("shock", Cards());
    }

    [Fact]
    public async Task MergingNeedsACleanDeckAndSomethingNew()
    {
        await _branches.CreateAsync(DeckId, _deck, "budget");
        await _branches.SwitchAsync(DeckId, _deck, "main");
        Assert.Contains("nothing new", (await Assert.ThrowsAsync<InvalidOperationException>(() => _branches.PlanMergeAsync(DeckId, _deck, "budget"))).Message);

        Add("shock");
        Assert.Contains("Commit your changes", (await Assert.ThrowsAsync<InvalidOperationException>(() => _branches.MergeAsync(DeckId, _deck, "budget", []))).Message);
        Assert.Contains("shock", Cards());
    }

    [Fact]
    public async Task OnlyAnotherBranchThanMainCanBeDeleted()
    {
        await _branches.CreateAsync(DeckId, _deck, "budget");
        await Assert.ThrowsAsync<InvalidOperationException>(() => _branches.DeleteAsync(DeckId, "budget"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _branches.DeleteAsync(DeckId, "main"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _branches.DeleteAsync(DeckId, "nope"));

        await _branches.SwitchAsync(DeckId, _deck, "main");
        await _branches.DeleteAsync(DeckId, "budget");

        Assert.Equal(["main"], (await _branches.ListAsync(DeckId)).Select(branch => branch.Name));
    }

    /// \brief Commits some changes on a new branch "budget", then others on main (the deck ends on main).
    private async Task BudgetAndMainAsync(Action budget, Action main)
    {
        await _branches.CreateAsync(DeckId, _deck, "budget");
        budget();
        await CommitAsync("On budget");
        await _branches.SwitchAsync(DeckId, _deck, "main");
        main();
        await CommitAsync("On main");
    }

    private Task CommitAsync(string message)
    {
        _time.Advance(TimeSpan.FromMinutes(1));
        return _commits.CommitChangesAsync(DeckId, _deck, message);
    }

    private void Add(string name) =>
        _deck.AddCard(name, "p-" + name, DeckZone.Mainboard, oracleCard: new OracleCard(name, "Artifact", ColorIdentity.Parse("")));

    private void Remove(string name) => _deck.ReplaceEntries(_deck.Entries.Where(entry => entry.OracleId != name).ToArray());

    private string[] Cards() => _deck.Entries.Select(entry => entry.CardName).Order(StringComparer.Ordinal).ToArray();
}
