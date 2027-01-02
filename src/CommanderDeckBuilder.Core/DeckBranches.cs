namespace CommanderDeckBuilder.Core;

/// \brief A branch as stored: its name and its last commit.
/// \param Name The branch name.
/// \param HeadCommitId Its HEAD.
/// \param WorkingCopy The deck as it was when the branch was last left, or null when it never was.
public sealed record DeckBranchHead(string Name, string HeadCommitId, DeckSnapshot? WorkingCopy = null);

/// \brief A branch as shown.
/// \param Name The branch name.
/// \param Head Its last commit.
/// \param IsCurrent Whether the open deck is on it.
/// \param UnmergedCommits How many of its commits the current branch does not have.
/// \param HasUncommittedChanges Whether changes wait on it uncommitted (for the branches the deck is not on).
public sealed record DeckBranch(string Name, DeckCommit Head, bool IsCurrent, int UnmergedCommits, bool HasUncommittedChanges = false);

/// \brief Branches of a deck: try a variant, compare it, bring it back.
/// \details The working copy is the open deck; the other branches keep theirs in the store, uncommitted changes included.
public interface IDeckBranchService
{
    /// \brief Gets the name of the branch the deck is on.
    Task<string> GetCurrentAsync(Guid deckId);

    /// \brief Lists the branches: main first, then by name.
    Task<IReadOnlyList<DeckBranch>> ListAsync(Guid deckId);

    /// \brief Creates a branch at HEAD and moves the deck onto it; the uncommitted changes come along.
    /// \return The trimmed name of the new branch.
    /// \exception ArgumentException The name is blank or taken.
    Task<string> CreateAsync(Guid deckId, Deck workingCopy, string name);

    /// \brief Moves the deck onto another branch: the working copy is kept for the branch left and replaced by the other's.
    /// \return The HEAD of the branch.
    /// \exception InvalidOperationException There is no such branch.
    Task<DeckCommit> SwitchAsync(Guid deckId, Deck workingCopy, string name);

    /// \brief Deletes a branch with the commits no other branch has.
    /// \exception InvalidOperationException It is main, the current branch or unknown.
    Task DeleteAsync(Guid deckId, string name);

    /// \brief Computes what changes going from the open deck to the last commit of a branch.
    DeckDiffResult Compare(Deck workingCopy, DeckBranch branch);

    /// \brief Prepares the merge of a branch into the current one.
    /// \exception InvalidOperationException The deck has uncommitted changes, or the branch has nothing new.
    Task<DeckMerge> PlanMergeAsync(Guid deckId, Deck workingCopy, string name);

    /// \brief Merges the last commit of a branch into the current one with a merge commit; the deck becomes the result.
    /// \param takeTheirs The conflicting cards to take from the merged branch (the others stay as they are).
    /// \return The merge commit (the new HEAD).
    /// \exception InvalidOperationException The deck has uncommitted changes, or the branch has nothing new.
    Task<DeckCommit> MergeAsync(Guid deckId, Deck workingCopy, string name, IEnumerable<string> takeTheirs);
}

/// \brief Branches over an IDeckHistoryStore.
public sealed class DeckBranchService : IDeckBranchService
{
    private readonly IDeckHistoryStore _store;
    private readonly IDeckDiffService _diff;
    private readonly TimeProvider _time;

    /// \brief Creates the service.
    /// \param store Where commits and branches are kept.
    /// \param diff Compares deck states.
    /// \param time The clock of the merge commits.
    public DeckBranchService(IDeckHistoryStore store, IDeckDiffService diff, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(diff);
        ArgumentNullException.ThrowIfNull(time);
        _store = store;
        _diff = diff;
        _time = time;
    }

    /// <inheritdoc />
    public Task<string> GetCurrentAsync(Guid deckId) => _store.GetCurrentBranchAsync(deckId);

    /// <inheritdoc />
    public async Task<IReadOnlyList<DeckBranch>> ListAsync(Guid deckId)
    {
        var current = await _store.GetCurrentBranchAsync(deckId);
        var heads = await _store.ListBranchesAsync(deckId);
        var graph = await GraphAsync(deckId);
        var reached = heads.FirstOrDefault(head => head.Name == current) is { } mine ? graph.ReachableFrom(mine.HeadCommitId) : new HashSet<string>();
        return heads
            .OrderBy(head => head.Name != DeckVersionControlService.MainBranch)
            .ThenBy(head => head.Name, StringComparer.OrdinalIgnoreCase)
            .Select(head => new DeckBranch(
                head.Name,
                graph[head.HeadCommitId],
                head.Name == current,
                graph.ReachableFrom(head.HeadCommitId).Count(id => !reached.Contains(id)),
                head.Name != current && head.WorkingCopy is { } left && !_diff.ComputeDiff(graph[head.HeadCommitId].Snapshot, left).IsEmpty))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<string> CreateAsync(Guid deckId, Deck workingCopy, string name)
    {
        ArgumentNullException.ThrowIfNull(workingCopy);
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A branch needs a name.");
        }

        name = name.Trim();
        if ((await _store.ListBranchesAsync(deckId)).FirstOrDefault(branch => branch.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } taken)
        {
            throw new ArgumentException($"There is already a branch \"{taken.Name}\".");
        }

        // The uncommitted changes go to the new branch: the one left is as committed (but keeps its printings when nothing else changed).
        var head = await RequireHeadAsync(deckId);
        var working = DeckSnapshot.Of(workingCopy);
        var left = _diff.ComputeDiff(head.Snapshot, working).IsEmpty ? working : head.Snapshot;
        await _store.CreateBranchAsync(deckId, name, head.Id, left);
        return name;
    }

    /// <inheritdoc />
    public async Task<DeckCommit> SwitchAsync(Guid deckId, Deck workingCopy, string name)
    {
        ArgumentNullException.ThrowIfNull(workingCopy);
        await RequireBranchAsync(deckId, name);
        if (await _store.GetCurrentBranchAsync(deckId) != name)
        {
            var draft = await _store.SwitchBranchAsync(deckId, name, DeckSnapshot.Of(workingCopy));
            workingCopy.ReplaceEntries((draft ?? (await RequireHeadAsync(deckId)).Snapshot).ToEntries());
        }

        return await RequireHeadAsync(deckId);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid deckId, string name)
    {
        await RequireBranchAsync(deckId, name);
        if (name == DeckVersionControlService.MainBranch)
        {
            throw new InvalidOperationException("The branch \"main\" cannot be deleted.");
        }

        if (name == await _store.GetCurrentBranchAsync(deckId))
        {
            throw new InvalidOperationException("Switch to another branch before deleting this one.");
        }

        await _store.DeleteBranchAsync(deckId, name);
    }

    /// <inheritdoc />
    public DeckDiffResult Compare(Deck workingCopy, DeckBranch branch)
    {
        ArgumentNullException.ThrowIfNull(workingCopy);
        ArgumentNullException.ThrowIfNull(branch);
        return _diff.ComputeDiff(DeckSnapshot.Of(workingCopy), branch.Head.Snapshot);
    }

    /// <inheritdoc />
    public async Task<DeckMerge> PlanMergeAsync(Guid deckId, Deck workingCopy, string name) =>
        (await PrepareMergeAsync(deckId, workingCopy, name)).Merge;

    /// <inheritdoc />
    public async Task<DeckCommit> MergeAsync(Guid deckId, Deck workingCopy, string name, IEnumerable<string> takeTheirs)
    {
        ArgumentNullException.ThrowIfNull(takeTheirs);
        var (merge, head, theirs) = await PrepareMergeAsync(deckId, workingCopy, name);
        var merged = merge.Resolve(takeTheirs);
        var current = await _store.GetCurrentBranchAsync(deckId);
        var commit = new DeckCommit(
            DeckVersionControlService.NewCommitId(),
            deckId,
            head.Id,
            current,
            $"Merge \"{name}\" into \"{current}\"",
            _time.GetUtcNow(),
            merged,
            theirs.Id);
        await _store.AppendAsync(commit);
        workingCopy.ReplaceEntries(merged.ToEntries());
        workingCopy.MarkAsClean();
        return commit;
    }

    private async Task<(DeckMerge Merge, DeckCommit Head, DeckCommit Theirs)> PrepareMergeAsync(Guid deckId, Deck workingCopy, string name)
    {
        ArgumentNullException.ThrowIfNull(workingCopy);
        var branch = await RequireBranchAsync(deckId, name);
        var head = await RequireHeadAsync(deckId);
        var working = DeckSnapshot.Of(workingCopy);
        if (!_diff.ComputeDiff(head.Snapshot, working).IsEmpty)
        {
            throw new InvalidOperationException("Commit your changes before merging a branch.");
        }

        var graph = await GraphAsync(deckId);
        if (graph.ReachableFrom(head.Id).Contains(branch.HeadCommitId))
        {
            throw new InvalidOperationException($"\"{name}\" has nothing new to merge.");
        }

        var theirs = graph[branch.HeadCommitId];
        var ancestor = graph.CommonAncestorOf(head.Id, theirs.Id)?.Snapshot ?? DeckSnapshot.FromEntries([]);
        return (DeckMerge.Plan(ancestor, working, theirs.Snapshot, _diff), head, theirs);
    }

    private async Task<CommitGraph> GraphAsync(Guid deckId) => new(await _store.ListAllAsync(deckId));

    private async Task<DeckBranchHead> RequireBranchAsync(Guid deckId, string name) =>
        (await _store.ListBranchesAsync(deckId)).FirstOrDefault(branch => branch.Name == name)
        ?? throw new InvalidOperationException($"There is no branch \"{name}\".");

    private async Task<DeckCommit> RequireHeadAsync(Guid deckId) =>
        await _store.GetHeadAsync(deckId) ?? throw new InvalidOperationException("The deck has no history yet.");
}

/// \brief The commits of a deck linked by their parents, merged ones included.
public sealed class CommitGraph
{
    private readonly Dictionary<string, DeckCommit> _commits;

    /// \brief Builds the graph.
    /// \param commits Every commit of the deck.
    public CommitGraph(IEnumerable<DeckCommit> commits)
    {
        ArgumentNullException.ThrowIfNull(commits);
        _commits = commits.ToDictionary(commit => commit.Id, StringComparer.Ordinal);
    }

    /// \brief Gets a commit by id.
    public DeckCommit this[string id] => _commits[id];

    /// \brief Gets a commit and everything that came before it, on every branch that was merged into it.
    /// \param id The commit.
    /// \return The commit ids, nearest first.
    public IReadOnlySet<string> ReachableFrom(string id)
    {
        var reached = new HashSet<string>(StringComparer.Ordinal);
        var next = new Queue<string?>([id]);
        while (next.TryDequeue(out var current))
        {
            if (current is not null && _commits.TryGetValue(current, out var commit) && reached.Add(current))
            {
                next.Enqueue(commit.ParentId);
                next.Enqueue(commit.MergeParentId);
            }
        }

        return reached;
    }

    /// \brief Gets the last commit two commits share.
    /// \param left A commit.
    /// \param right Another commit.
    /// \return The common commit no other common commit comes after, or null when they share none.
    public DeckCommit? CommonAncestorOf(string left, string right)
    {
        var common = ReachableFrom(left).Intersect(ReachableFrom(right), StringComparer.Ordinal).ToArray();
        var older = common.SelectMany(id => ReachableFrom(id).Where(reached => reached != id)).ToHashSet(StringComparer.Ordinal);
        return common.Where(id => !older.Contains(id)).Select(id => _commits[id]).MaxBy(commit => commit.TimestampUtc);
    }
}
