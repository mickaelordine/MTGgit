using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Tests;

/// \brief Branches in SQLite: current branch, working copies, and which commits go away.
public sealed class SqliteDeckBranchTests : IDisposable
{
    private static readonly Guid DeckId = Guid.Parse("d0000000-0000-0000-0000-000000000001");

    private readonly SearchStorageFixture _fixture = new();
    private readonly SqliteDeckHistoryStore _store;

    public SqliteDeckBranchTests()
    {
        _fixture.Initialize();
        _store = new SqliteDeckHistoryStore(_fixture.Paths);
    }

    public void Dispose() => _fixture.Dispose();

    [Fact]
    public async Task EachBranchKeepsItsHeadAndItsWorkingCopy()
    {
        await _store.AppendAsync(Commit("a", null));
        Assert.Equal("main", await _store.GetCurrentBranchAsync(DeckId));

        await _store.CreateBranchAsync(DeckId, "budget", "a", Cards("main card"));
        await _store.AppendAsync(Commit("b", "a", "budget"));

        Assert.Equal("budget", await _store.GetCurrentBranchAsync(DeckId));
        Assert.Equal(["b", "a"], (await _store.ListAsync(DeckId)).Select(commit => commit.Id));
        Assert.Equal("main card", (await _store.SwitchBranchAsync(DeckId, "main", Cards("budget card")))!.Entries.Single().CardName);
        Assert.Equal(["a"], (await _store.ListAsync(DeckId)).Select(commit => commit.Id));
        Assert.Equal("budget card", (await _store.SwitchBranchAsync(DeckId, "budget", Cards("main card")))!.Entries.Single().CardName);
        Assert.Equal([("budget", "b"), ("main", "a")], (await _store.ListBranchesAsync(DeckId)).Select(branch => (branch.Name, branch.HeadCommitId)).Order());
    }

    [Fact]
    public async Task AHardResetKeepsTheCommitsOfTheOtherBranches()
    {
        await _store.AppendAsync(Commit("a", null));
        await _store.AppendAsync(Commit("b", "a"));
        await _store.CreateBranchAsync(DeckId, "budget", "b", Cards());
        await _store.AppendAsync(Commit("c", "b", "budget"));

        await _store.ResetHeadAsync(DeckId, "a");

        Assert.Equal(["a", "b"], await AllAsync());
        Assert.Equal([("budget", "a"), ("main", "b")], (await _store.ListBranchesAsync(DeckId)).Select(branch => (branch.Name, branch.HeadCommitId)).Order());
    }

    [Fact]
    public async Task DeletingASharedCommitMovesEveryBranchOnIt()
    {
        await _store.AppendAsync(Commit("a", null));
        await _store.AppendAsync(Commit("b", "a"));
        await _store.CreateBranchAsync(DeckId, "budget", "b", Cards());
        await _store.AppendAsync(Commit("c", "b", "budget"));

        await _store.DeleteAsync(DeckId, "b");

        Assert.Equal(["c", "a"], (await _store.ListAsync(DeckId)).Select(commit => commit.Id));
        await _store.SwitchBranchAsync(DeckId, "main", Cards());
        Assert.Equal("a", (await _store.GetHeadAsync(DeckId))!.Id);
    }

    [Fact]
    public async Task DeletingABranchDeletesOnlyTheCommitsNobodyElseHas()
    {
        await _store.AppendAsync(Commit("a", null));
        await _store.CreateBranchAsync(DeckId, "merged", "a", Cards());
        await _store.AppendAsync(Commit("b", "a", "merged"));
        await _store.SwitchBranchAsync(DeckId, "main", Cards());
        await _store.AppendAsync(Commit("m", "a") with { MergeParentId = "b" });
        await _store.CreateBranchAsync(DeckId, "gone", "m", Cards());
        await _store.AppendAsync(Commit("x", "m", "gone"));
        await _store.SwitchBranchAsync(DeckId, "main", Cards());

        await _store.DeleteBranchAsync(DeckId, "merged");
        await _store.DeleteBranchAsync(DeckId, "gone");

        Assert.Equal(["a", "b", "m"], await AllAsync());
        Assert.Equal("b", (await _store.GetHeadAsync(DeckId))!.MergeParentId);
        Assert.Equal(["main"], (await _store.ListBranchesAsync(DeckId)).Select(branch => branch.Name));
    }

    [Fact]
    public async Task DeletingTheDeckLeavesNothingOfItsBranches()
    {
        var decks = new SqliteDeckRepository(_fixture.Paths);
        await decks.SaveAsync(DeckId, "Goblins", Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R"))));
        await _store.AppendAsync(Commit("a", null));
        await _store.CreateBranchAsync(DeckId, "budget", "a", Cards());
        await _store.AppendAsync(Commit("m", "a", "budget") with { MergeParentId = "a" });

        await decks.DeleteDeckAsync(DeckId);

        using var connection = new SqliteConnection(_fixture.Paths.ConnectionString);
        foreach (var table in new[] { "DeckBranches", "DeckCurrentBranches", "DeckBranchDrafts", "DeckMerges", "DeckCommits" })
        {
            Assert.Equal(0, connection.ExecuteScalar<int>($"SELECT COUNT(*) FROM {table}"));
        }
    }

    private async Task<string[]> AllAsync() => (await _store.ListAllAsync(DeckId)).Select(commit => commit.Id).Order(StringComparer.Ordinal).ToArray();

    private static DeckCommit Commit(string id, string? parent, string branch = "main") =>
        new(id, DeckId, parent, branch, "msg " + id, DateTimeOffset.UnixEpoch, Cards());

    private static DeckSnapshot Cards(params string[] names)
    {
        var deck = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));
        foreach (var name in names)
        {
            deck.AddCard(name, "p-" + name, DeckZone.Mainboard, oracleCard: new OracleCard(name, "Artifact", ColorIdentity.Parse("")));
        }

        return DeckSnapshot.Of(deck);
    }
}
