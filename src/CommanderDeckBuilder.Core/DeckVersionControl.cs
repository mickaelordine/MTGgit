namespace CommanderDeckBuilder.Core;

/// \brief One immutable commit of a deck's history.
/// \param Id The commit id (32 hex characters).
/// \param DeckId The deck.
/// \param ParentId The previous commit, or null for the initial commit.
/// \param Branch The branch ("main").
/// \param Message The non-empty commit message.
/// \param TimestampUtc When the commit was made.
/// \param Snapshot The deck entries at that moment.
public sealed record DeckCommit(
    string Id,
    Guid DeckId,
    string? ParentId,
    string Branch,
    string Message,
    DateTimeOffset TimestampUtc,
    DeckSnapshot Snapshot)
{
    /// \brief Gets the short id shown in the history (first 7 characters).
    public string ShortId => Id.Length <= 7 ? Id : Id[..7];
}

/// \brief Stores the commits of each deck and the HEAD of its main branch.
public interface IDeckHistoryStore
{
    /// \brief Gets the HEAD commit of main.
    /// \return The HEAD, or null when the deck has no history.
    Task<DeckCommit?> GetHeadAsync(Guid deckId, CancellationToken cancellationToken = default);

    /// \brief Gets one commit of a deck.
    /// \return The commit, or null when the deck has no such commit.
    Task<DeckCommit?> GetAsync(Guid deckId, string commitId, CancellationToken cancellationToken = default);

    /// \brief Lists the history of main, HEAD first, following the parents.
    Task<IReadOnlyList<DeckCommit>> ListAsync(Guid deckId, CancellationToken cancellationToken = default);

    /// \brief Stores a commit and makes it the HEAD of its branch (one transaction).
    Task AppendAsync(DeckCommit commit, CancellationToken cancellationToken = default);

    /// \brief Moves the HEAD of main back to a commit and deletes the commits that came after it (one transaction).
    Task ResetHeadAsync(Guid deckId, string commitId, CancellationToken cancellationToken = default);

    /// \brief Deletes one commit of main: its child now follows its parent, and HEAD moves to the parent when it was HEAD (one transaction).
    /// \exception InvalidOperationException The commit is not in the history of main.
    Task DeleteAsync(Guid deckId, string commitId, CancellationToken cancellationToken = default);
}

/// \brief Git-like version control of a deck: commits on main, diff of the working copy, rollbacks (#8).
/// \details The working copy is the open deck itself (auto-saved by the library); the methods receive it.
public interface IDeckVersionControlService
{
    /// \brief Creates main with the "Initial deck creation" commit, unless the deck already has a history.
    /// \return The HEAD commit.
    Task<DeckCommit> InitializeAsync(Guid deckId, Deck deck);

    /// \brief Commits the working copy with a mandatory message; the deck becomes clean.
    /// \exception ArgumentException The message is empty or blank.
    /// \exception InvalidOperationException Nothing changed since HEAD, or the deck has no history.
    Task<DeckCommit> CommitChangesAsync(Guid deckId, Deck workingCopy, string message);

    /// \brief Computes what the working copy changes compared with HEAD.
    Task<DeckDiffResult> DiffWithHeadAsync(Guid deckId, Deck workingCopy);

    /// \brief Lists the history of main, HEAD first.
    Task<IReadOnlyList<DeckCommit>> GetHistoryAsync(Guid deckId);

    /// \brief Computes what a deck changes compared with a commit (no storage access).
    DeckDiffResult DiffWith(DeckCommit commit, Deck workingCopy);

    /// \brief Computes what a commit changed: its parent (an empty deck for the initial commit) against it.
    /// \param commit The commit.
    /// \param history The history the parent is looked up in.
    DeckDiffResult DiffWithParent(DeckCommit commit, IReadOnlyList<DeckCommit> history);

    /// \brief Puts a commit's state into the working copy; the history is kept, so the change can be committed.
    /// \exception InvalidOperationException The commit is not in the deck's history.
    Task RestoreAsync(Guid deckId, Deck workingCopy, string commitId);

    /// \brief Moves HEAD back to a commit, deletes the newer commits and puts that state into the (clean) working copy.
    /// \return The new HEAD.
    Task<DeckCommit> HardResetAsync(Guid deckId, Deck workingCopy, string commitId);

    /// \brief Puts one card back to its state in a commit (absent there: removed); the other cards are untouched.
    Task RestoreCardAsync(Guid deckId, Deck workingCopy, string commitId, string oracleId);

    /// \brief Picks the commit a card shown in a commit's own diff (vs its parent) is restored from (no storage access).
    /// \details The card as the commit left it, when the deck no longer has it that way; else (the commit removed the
    ///          card, or the deck still has it as committed) the card as it was before the commit: the change is undone.
    /// \param commit The commit whose change is shown.
    /// \param history The history the parent is looked up in.
    /// \param workingCopy The deck.
    /// \param oracleId The card.
    /// \return The source of the single-card restore, or null when there is nothing to restore.
    DeckCommit? RestoreSourceOf(DeckCommit commit, IReadOnlyList<DeckCommit> history, Deck workingCopy, string oracleId);

    /// \brief Deletes a commit that is not worth keeping; the working copy is untouched (deleting HEAD leaves its changes uncommitted).
    /// \return The HEAD after the deletion.
    /// \exception InvalidOperationException The commit is the initial one, or not in the deck's history.
    Task<DeckCommit> DeleteCommitAsync(Guid deckId, string commitId);
}

/// \brief Version control over an IDeckHistoryStore.
public sealed class DeckVersionControlService : IDeckVersionControlService
{
    /// \brief The only branch.
    public const string MainBranch = "main";

    /// \brief The message of the commit every deck starts with.
    public const string InitialCommitMessage = "Initial deck creation";

    /// \brief Why a commit without a message is refused.
    public const string MissingMessageError = "A commit needs a message.";

    /// \brief Why deleting the initial commit is refused.
    public const string InitialCommitDeletionError = "The initial commit cannot be deleted.";

    private readonly IDeckHistoryStore _store;
    private readonly IDeckDiffService _diff;
    private readonly TimeProvider _time;

    /// \brief Creates the service.
    /// \param store Where commits are kept.
    /// \param diff Compares deck states.
    /// \param time The clock of the commit timestamps.
    public DeckVersionControlService(IDeckHistoryStore store, IDeckDiffService diff, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(diff);
        ArgumentNullException.ThrowIfNull(time);
        _store = store;
        _diff = diff;
        _time = time;
    }

    /// <inheritdoc />
    public async Task<DeckCommit> InitializeAsync(Guid deckId, Deck deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        if (await _store.GetHeadAsync(deckId) is { } head)
        {
            return head;
        }

        var initial = NewCommit(deckId, parentId: null, InitialCommitMessage, deck);
        await _store.AppendAsync(initial);
        return initial;
    }

    /// <inheritdoc />
    public async Task<DeckCommit> CommitChangesAsync(Guid deckId, Deck workingCopy, string message)
    {
        ArgumentNullException.ThrowIfNull(workingCopy);
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException(MissingMessageError, nameof(message));
        }

        var head = await RequireHeadAsync(deckId);
        if (_diff.ComputeDiff(head.Snapshot, DeckSnapshot.Of(workingCopy)).IsEmpty)
        {
            throw new InvalidOperationException("Nothing to commit: the deck is the same as the last commit.");
        }

        var commit = NewCommit(deckId, head.Id, message.Trim(), workingCopy);
        await _store.AppendAsync(commit);
        workingCopy.MarkAsClean();
        return commit;
    }

    /// <inheritdoc />
    public async Task<DeckDiffResult> DiffWithHeadAsync(Guid deckId, Deck workingCopy)
    {
        ArgumentNullException.ThrowIfNull(workingCopy);
        return DiffWith(await RequireHeadAsync(deckId), workingCopy);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<DeckCommit>> GetHistoryAsync(Guid deckId) => _store.ListAsync(deckId);

    /// <inheritdoc />
    public DeckDiffResult DiffWith(DeckCommit commit, Deck workingCopy)
    {
        ArgumentNullException.ThrowIfNull(commit);
        ArgumentNullException.ThrowIfNull(workingCopy);
        return _diff.ComputeDiff(commit.Snapshot, DeckSnapshot.Of(workingCopy));
    }

    /// <inheritdoc />
    public async Task RestoreAsync(Guid deckId, Deck workingCopy, string commitId)
    {
        ArgumentNullException.ThrowIfNull(workingCopy);
        var commit = await RequireCommitAsync(deckId, commitId);
        workingCopy.ReplaceEntries(commit.Snapshot.ToEntries());
    }

    /// <inheritdoc />
    public async Task<DeckCommit> HardResetAsync(Guid deckId, Deck workingCopy, string commitId)
    {
        ArgumentNullException.ThrowIfNull(workingCopy);
        var target = await RequireCommitAsync(deckId, commitId);
        await _store.ResetHeadAsync(deckId, target.Id);
        workingCopy.ReplaceEntries(target.Snapshot.ToEntries());
        workingCopy.MarkAsClean();
        return target;
    }

    /// <inheritdoc />
    public async Task RestoreCardAsync(Guid deckId, Deck workingCopy, string commitId, string oracleId)
    {
        ArgumentNullException.ThrowIfNull(workingCopy);
        var commit = await RequireCommitAsync(deckId, commitId);
        workingCopy.ReplaceCard(oracleId, commit.Snapshot.EntriesOf(oracleId).Select(entry => entry.ToEntry()));
    }

    /// <inheritdoc />
    public DeckCommit? RestoreSourceOf(DeckCommit commit, IReadOnlyList<DeckCommit> history, Deck workingCopy, string oracleId)
    {
        ArgumentNullException.ThrowIfNull(commit);
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(workingCopy);
        var current = DeckSnapshot.Of(workingCopy);
        if (commit.Snapshot.EntriesOf(oracleId).Count > 0 && !HasSameCard(commit.Snapshot, current, oracleId))
        {
            return commit;
        }

        // The initial commit has nothing before it, and a deck never loses its Commander card.
        return ParentOf(commit, history) is { } parent
            && !HasSameCard(parent.Snapshot, current, oracleId)
            && (parent.Snapshot.EntriesOf(oracleId).Count > 0 || current.EntriesOf(oracleId).All(entry => entry.Zone != DeckZone.Commander))
                ? parent
                : null;
    }

    /// <inheritdoc />
    public async Task<DeckCommit> DeleteCommitAsync(Guid deckId, string commitId)
    {
        var commit = await RequireCommitAsync(deckId, commitId);
        if (commit.ParentId is null)
        {
            throw new InvalidOperationException(InitialCommitDeletionError);
        }

        await _store.DeleteAsync(deckId, commit.Id);
        return await RequireHeadAsync(deckId);
    }

    /// <inheritdoc />
    public DeckDiffResult DiffWithParent(DeckCommit commit, IReadOnlyList<DeckCommit> history)
    {
        ArgumentNullException.ThrowIfNull(commit);
        ArgumentNullException.ThrowIfNull(history);
        return _diff.ComputeDiff(ParentOf(commit, history)?.Snapshot ?? DeckSnapshot.FromEntries([]), commit.Snapshot);
    }

    /// \brief Whether the diff sees no change of one card between two states (absent from both counts as the same).
    private bool HasSameCard(DeckSnapshot left, DeckSnapshot right, string oracleId) =>
        _diff.ComputeDiff(DeckSnapshot.FromEntries(left.EntriesOf(oracleId)), DeckSnapshot.FromEntries(right.EntriesOf(oracleId))).IsEmpty;

    private static DeckCommit? ParentOf(DeckCommit commit, IReadOnlyList<DeckCommit> history) =>
        history.FirstOrDefault(candidate => candidate.Id == commit.ParentId);

    private async Task<DeckCommit> RequireCommitAsync(Guid deckId, string commitId) =>
        await _store.GetAsync(deckId, commitId) ?? throw new InvalidOperationException("The commit is not in the history of this deck.");

    private async Task<DeckCommit> RequireHeadAsync(Guid deckId) =>
        await _store.GetHeadAsync(deckId) ?? throw new InvalidOperationException("The deck has no history yet.");

    private DeckCommit NewCommit(Guid deckId, string? parentId, string message, Deck deck) =>
        new(Guid.NewGuid().ToString("N"), deckId, parentId, MainBranch, message, _time.GetUtcNow(), DeckSnapshot.Of(deck));
}
