using CommanderDeckBuilder.Core;
using Microsoft.Extensions.Time.Testing;

namespace CommanderDeckBuilder.Tests;

/// \brief Commits on main: the initial commit, message validation, HEAD and the working-copy diff (#8).
public sealed class DeckVersionControlServiceTests
{
    private static readonly OracleCard SolRing = new("Sol Ring", "Artifact", ColorIdentity.Parse(""));
    private static readonly Guid DeckId = Guid.Parse("d0000000-0000-0000-0000-000000000001");

    private readonly InMemoryDeckHistoryStore _store = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 6, 15, 30, 0, TimeSpan.Zero));

    [Fact]
    public async Task ANewDeckStartsMainWithTheInitialCommit()
    {
        var deck = KrenkoDeck();

        var commit = await Service().InitializeAsync(DeckId, deck);

        Assert.Equal(("main", "Initial deck creation", (string?)null, _time.GetUtcNow()), (commit.Branch, commit.Message, commit.ParentId, commit.TimestampUtc));
        Assert.Matches("^[0-9a-f]{32}$", commit.Id);
        Assert.Equal(commit.Id[..7], commit.ShortId);
        Assert.Equal(["o-krenko"], commit.Snapshot.Entries.Select(entry => entry.OracleId));
        Assert.Equal(commit.Id, (await _store.GetHeadAsync(DeckId))!.Id);
    }

    [Fact]
    public async Task InitializingAgainKeepsTheHistory()
    {
        var service = Service();
        var first = await service.InitializeAsync(DeckId, KrenkoDeck());

        var again = await service.InitializeAsync(DeckId, KrenkoDeck());

        Assert.Equal(first.Id, again.Id);
        Assert.Single(await service.GetHistoryAsync(DeckId));
    }

    [Fact]
    public async Task ACommitStoresTheWorkingCopyAsTheNewHead()
    {
        var service = Service();
        var deck = KrenkoDeck();
        var initial = await service.InitializeAsync(DeckId, deck);
        deck.AddCard("o-ring", "p-ring", DeckZone.Mainboard, oracleCard: SolRing);
        _time.Advance(TimeSpan.FromMinutes(5));

        var commit = await service.CommitChangesAsync(DeckId, deck, "  Add ramp  ");

        Assert.Equal(("Add ramp", initial.Id, _time.GetUtcNow()), (commit.Message, commit.ParentId, commit.TimestampUtc));
        Assert.Equal(["o-krenko", "o-ring"], commit.Snapshot.Entries.Select(entry => entry.OracleId));
        Assert.Equal([commit.Id, initial.Id], (await service.GetHistoryAsync(DeckId)).Select(found => found.Id));
        Assert.False(deck.IsDirty);
        Assert.True((await service.DiffWithHeadAsync(DeckId, deck)).IsEmpty);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public async Task ACommitNeedsAMessage(string message)
    {
        var service = Service();
        var deck = KrenkoDeck();
        await service.InitializeAsync(DeckId, deck);
        deck.AddCard("o-ring", "p-ring", DeckZone.Mainboard, oracleCard: SolRing);

        var error = await Assert.ThrowsAsync<ArgumentException>(() => service.CommitChangesAsync(DeckId, deck, message));

        Assert.StartsWith("A commit needs a message.", error.Message);
        Assert.Single(await service.GetHistoryAsync(DeckId));
    }

    [Fact]
    public async Task ThereIsNothingToCommitWhenTheDeckEqualsHead()
    {
        var service = Service();
        var deck = KrenkoDeck();
        await service.InitializeAsync(DeckId, deck);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CommitChangesAsync(DeckId, deck, "Nothing"));

        Assert.Equal("Nothing to commit: the deck is the same as the last commit.", error.Message);
    }

    [Fact]
    public async Task TheDiffWithHeadShowsWhatIsNotCommittedYet()
    {
        var service = Service();
        var deck = KrenkoDeck();
        await service.InitializeAsync(DeckId, deck);
        deck.AddCard("o-ring", "p-ring", DeckZone.Mainboard, oracleCard: SolRing);

        var diff = await service.DiffWithHeadAsync(DeckId, deck);

        Assert.Equal("Sol Ring", Assert.Single(diff.AddedCards).Card.Name);
    }

    [Fact]
    public async Task ACommitsOwnDiffComparesItWithItsParentAndTheInitialCommitWithAnEmptyDeck()
    {
        var service = Service();
        var deck = KrenkoDeck();
        var initial = await service.InitializeAsync(DeckId, deck);
        deck.AddCard("o-ring", "p-ring", DeckZone.Mainboard, oracleCard: SolRing);
        var second = await service.CommitChangesAsync(DeckId, deck, "Add ramp");
        var history = await service.GetHistoryAsync(DeckId);

        Assert.Equal(["Sol Ring"], service.DiffWithParent(second, history).AddedCards.Select(change => change.Card.Name));
        Assert.Equal(["Krenko, Mob Boss"], service.DiffWithParent(initial, history).AddedCards.Select(change => change.Card.Name));
    }

    [Fact]
    public async Task CommittingADeckWithoutHistoryIsRefused()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Service().CommitChangesAsync(DeckId, KrenkoDeck(), "First"));

        Assert.Equal("The deck has no history yet.", error.Message);
    }

    private DeckVersionControlService Service() => new(_store, new DeckDiffService(), _time);

    private static Deck KrenkoDeck()
    {
        var deck = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));
        deck.AddCard("o-krenko", "p-krenko", DeckZone.Commander, oracleCard: new OracleCard("Krenko, Mob Boss", "Legendary Creature", ColorIdentity.Parse("R")));
        deck.MarkAsClean();
        return deck;
    }
}

/// \brief History store in memory: commits and branches per deck.
internal sealed class InMemoryDeckHistoryStore : IDeckHistoryStore
{
    private readonly List<DeckCommit> _commits = [];
    private readonly Dictionary<(Guid Deck, string Branch), string> _heads = [];
    private readonly Dictionary<(Guid Deck, string Branch), DeckSnapshot> _drafts = [];
    private readonly Dictionary<Guid, string> _current = [];

    public Task<DeckCommit?> GetHeadAsync(Guid deckId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_heads.TryGetValue((deckId, CurrentOf(deckId)), out var head) ? Find(deckId, head) : null);

    public Task<DeckCommit?> GetAsync(Guid deckId, string commitId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Find(deckId, commitId));

    public async Task<IReadOnlyList<DeckCommit>> ListAsync(Guid deckId, CancellationToken cancellationToken = default)
    {
        var history = new List<DeckCommit>();
        for (var commit = await GetHeadAsync(deckId, cancellationToken); commit is not null; commit = commit.ParentId is null ? null : Find(deckId, commit.ParentId))
        {
            history.Add(commit);
        }

        return history;
    }

    public Task AppendAsync(DeckCommit commit, CancellationToken cancellationToken = default)
    {
        _commits.Add(commit);
        _heads[(commit.DeckId, commit.Branch)] = commit.Id;
        return Task.CompletedTask;
    }

    public Task ResetHeadAsync(Guid deckId, string commitId, CancellationToken cancellationToken = default)
    {
        _heads[(deckId, CurrentOf(deckId))] = commitId;
        DeleteUnreachable(deckId);
        return Task.CompletedTask;
    }

    public async Task DeleteAsync(Guid deckId, string commitId, CancellationToken cancellationToken = default)
    {
        var history = await ListAsync(deckId, cancellationToken);
        var commit = history.FirstOrDefault(candidate => candidate.Id == commitId)
            ?? throw new InvalidOperationException("The commit is not in the history of this branch.");
        foreach (var child in _commits.Where(candidate => candidate.ParentId == commitId).ToArray())
        {
            _commits[_commits.IndexOf(child)] = child with { ParentId = commit.ParentId };
        }

        foreach (var branch in _heads.Where(head => head.Value == commitId && commit.ParentId is not null).Select(head => head.Key).ToArray())
        {
            _heads[branch] = commit.ParentId!;
        }

        _commits.Remove(commit);
    }

    public Task<IReadOnlyList<DeckCommit>> ListAllAsync(Guid deckId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<DeckCommit>>(_commits.Where(commit => commit.DeckId == deckId).ToArray());

    public Task<string> GetCurrentBranchAsync(Guid deckId, CancellationToken cancellationToken = default) => Task.FromResult(CurrentOf(deckId));

    public Task<IReadOnlyList<DeckBranchHead>> ListBranchesAsync(Guid deckId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<DeckBranchHead>>(_heads.Where(head => head.Key.Deck == deckId).Select(head => new DeckBranchHead(head.Key.Branch, head.Value, _drafts.GetValueOrDefault(head.Key))).ToArray());

    public Task CreateBranchAsync(Guid deckId, string name, string headCommitId, DeckSnapshot leftWorkingCopy, CancellationToken cancellationToken = default)
    {
        _heads[(deckId, name)] = headCommitId;
        return SwitchBranchAsync(deckId, name, leftWorkingCopy, cancellationToken);
    }

    public Task<DeckSnapshot?> SwitchBranchAsync(Guid deckId, string name, DeckSnapshot leftWorkingCopy, CancellationToken cancellationToken = default)
    {
        _drafts[(deckId, CurrentOf(deckId))] = leftWorkingCopy;
        _current[deckId] = name;
        return Task.FromResult(_drafts.GetValueOrDefault((deckId, name)));
    }

    public Task DeleteBranchAsync(Guid deckId, string name, CancellationToken cancellationToken = default)
    {
        _heads.Remove((deckId, name));
        _drafts.Remove((deckId, name));
        DeleteUnreachable(deckId);
        return Task.CompletedTask;
    }

    private string CurrentOf(Guid deckId) => _current.GetValueOrDefault(deckId, DeckVersionControlService.MainBranch);

    private void DeleteUnreachable(Guid deckId)
    {
        var graph = new CommitGraph(_commits.Where(commit => commit.DeckId == deckId));
        var kept = _heads.Where(head => head.Key.Deck == deckId).SelectMany(head => graph.ReachableFrom(head.Value)).ToHashSet();
        _commits.RemoveAll(commit => commit.DeckId == deckId && !kept.Contains(commit.Id));
    }

    private DeckCommit? Find(Guid deckId, string commitId) =>
        _commits.SingleOrDefault(commit => commit.DeckId == deckId && commit.Id == commitId);
}
