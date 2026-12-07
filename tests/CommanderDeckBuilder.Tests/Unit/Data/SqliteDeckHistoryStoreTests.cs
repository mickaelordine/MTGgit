using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;

namespace CommanderDeckBuilder.Tests;

/// \brief Commits and the HEAD of main are stored in SQLite (DeckCommits, DeckBranches) (#8).
public sealed class SqliteDeckHistoryStoreTests
{
    private static readonly Guid DeckId = Guid.Parse("d0000000-0000-0000-0000-000000000001");
    private static readonly Guid OtherDeckId = Guid.Parse("d0000000-0000-0000-0000-000000000002");

    [Fact]
    public void ASnapshotSurvivesTheJsonRoundTrip()
    {
        var snapshot = Snapshot(
            new SnapshotEntry("o-ring", "Sol Ring", "Artifact", "", "p-ring", DeckZone.Mainboard, 1, ["#!staple", "#ramp"]),
            new SnapshotEntry("o-bolt", "Lightning Bolt", "Instant", "R", "p-bolt", DeckZone.Considering, 2, []));

        var json = DeckSnapshotJson.Serialize(snapshot);
        var back = DeckSnapshotJson.Deserialize(json);

        Assert.Contains("\"Considering\"", json);
        Assert.Equal(Describe(snapshot), Describe(back));
    }

    [Fact]
    public async Task CommitsAreStoredAndListedFromHeadThroughTheirParents()
    {
        using var fixture = Storage();
        var store = new SqliteDeckHistoryStore(fixture.Paths);
        var first = Commit("aaaaaaaa", null, "Initial deck creation", 0);
        var second = Commit("bbbbbbbb", first.Id, "Add ramp", 1, new SnapshotEntry("o-ring", "Sol Ring", "Artifact", "", "p-ring", DeckZone.Mainboard, 1, ["#ramp"]));
        var third = Commit("cccccccc", second.Id, "Cut", 2);

        foreach (var commit in new[] { first, second, third })
        {
            await store.AppendAsync(commit);
        }

        Assert.Equal(third.Id, (await store.GetHeadAsync(DeckId))!.Id);
        var history = await store.ListAsync(DeckId);
        Assert.Equal(["cccccccc", "bbbbbbbb", "aaaaaaaa"], history.Select(commit => commit.Id));
        var loaded = history[1];
        Assert.Equal((DeckId, "aaaaaaaa", "main", "Add ramp", second.TimestampUtc), (loaded.DeckId, loaded.ParentId, loaded.Branch, loaded.Message, loaded.TimestampUtc));
        Assert.Equal(Describe(second.Snapshot), Describe(loaded.Snapshot));
        Assert.Equal("Add ramp", (await store.GetAsync(DeckId, "bbbbbbbb"))!.Message);
    }

    [Fact]
    public async Task ADeckWithoutHistoryHasNoHead()
    {
        using var fixture = Storage();
        var store = new SqliteDeckHistoryStore(fixture.Paths);

        Assert.Null(await store.GetHeadAsync(DeckId));
        Assert.Empty(await store.ListAsync(DeckId));
        Assert.Null(await store.GetAsync(DeckId, "aaaaaaaa"));
    }

    [Fact]
    public async Task EachDeckHasItsOwnHistory()
    {
        using var fixture = Storage();
        var store = new SqliteDeckHistoryStore(fixture.Paths);
        await store.AppendAsync(Commit("aaaaaaaa", null, "Initial deck creation", 0));
        await store.AppendAsync(Commit("dddddddd", null, "Initial deck creation", 0) with { DeckId = OtherDeckId });

        Assert.Equal(["aaaaaaaa"], (await store.ListAsync(DeckId)).Select(commit => commit.Id));
        Assert.Null(await store.GetAsync(DeckId, "dddddddd"));
    }

    private static SearchStorageFixture Storage()
    {
        var fixture = new SearchStorageFixture();
        fixture.Initialize();
        return fixture;
    }

    private static DeckCommit Commit(string id, string? parent, string message, int minutes, params SnapshotEntry[] entries) =>
        new(id, DeckId, parent, "main", message, new DateTimeOffset(2026, 12, 6, 15, minutes, 0, TimeSpan.Zero), Snapshot(entries));

    private static DeckSnapshot Snapshot(params SnapshotEntry[] entries) => DeckSnapshot.FromEntries(entries);

    private static string[] Describe(DeckSnapshot snapshot) =>
        snapshot.Entries.Select(entry =>
            $"{entry.OracleId}|{entry.CardName}|{entry.TypeLine}|{entry.ColorIdentity}|{entry.PrintingId}|{entry.Zone}|{entry.Quantity}|{string.Join(",", entry.Tags)}").ToArray();
}

/// \brief A hard reset in SQLite moves the HEAD of main back and deletes the newer commits (#8 R6).
public sealed class SqliteDeckHistoryResetTests
{
    private static readonly Guid DeckId = Guid.Parse("d0000000-0000-0000-0000-000000000001");

    [Fact]
    public async Task ResettingHeadDeletesTheCommitsAfterTheTarget()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var store = new SqliteDeckHistoryStore(fixture.Paths);
        await store.AppendAsync(Commit("aaaaaaaa", null));
        await store.AppendAsync(Commit("bbbbbbbb", "aaaaaaaa"));
        await store.AppendAsync(Commit("cccccccc", "bbbbbbbb"));

        await store.ResetHeadAsync(DeckId, "aaaaaaaa");

        Assert.Equal("aaaaaaaa", (await store.GetHeadAsync(DeckId))!.Id);
        Assert.Equal(["aaaaaaaa"], (await store.ListAsync(DeckId)).Select(commit => commit.Id));
        Assert.Null(await store.GetAsync(DeckId, "cccccccc"));
    }

    [Fact]
    public async Task ResettingToACommitOutsideTheHistoryIsRefused()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var store = new SqliteDeckHistoryStore(fixture.Paths);
        await store.AppendAsync(Commit("aaaaaaaa", null));

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ResetHeadAsync(DeckId, "zzzzzzzz"));
        Assert.Equal("aaaaaaaa", (await store.GetHeadAsync(DeckId))!.Id);
    }

    [Fact]
    public async Task DeletingACommitRelinksItsChildInSqlite()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var store = new SqliteDeckHistoryStore(fixture.Paths);
        await store.AppendAsync(Commit("aaaaaaaa", null));
        await store.AppendAsync(Commit("bbbbbbbb", "aaaaaaaa"));
        await store.AppendAsync(Commit("cccccccc", "bbbbbbbb"));

        await store.DeleteAsync(DeckId, "bbbbbbbb");

        Assert.Equal([("cccccccc", (string?)"aaaaaaaa"), ("aaaaaaaa", null)],
            (await store.ListAsync(DeckId)).Select(commit => (commit.Id, commit.ParentId)));
        Assert.Null(await store.GetAsync(DeckId, "bbbbbbbb"));
    }

    [Fact]
    public async Task DeletingHeadInSqliteMovesHeadToItsParent()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var store = new SqliteDeckHistoryStore(fixture.Paths);
        await store.AppendAsync(Commit("aaaaaaaa", null));
        await store.AppendAsync(Commit("bbbbbbbb", "aaaaaaaa"));

        await store.DeleteAsync(DeckId, "bbbbbbbb");

        Assert.Equal("aaaaaaaa", (await store.GetHeadAsync(DeckId))!.Id);
        Assert.Equal(["aaaaaaaa"], (await store.ListAsync(DeckId)).Select(commit => commit.Id));
    }

    private static DeckCommit Commit(string id, string? parent) =>
        new(id, DeckId, parent, "main", "msg " + id, DateTimeOffset.UnixEpoch, DeckSnapshot.FromEntries([]));
}
