using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.UI;

/// \brief Holds the deck currently open in the editor and keeps the identity theme in step with its Commanders.
/// \details Every view model reads the deck from here and listens to Changed, so a change made in one panel
///          (a new Commander, an added card) is visible in all the others.
public sealed class DeckSession
{
    private readonly IColorIdentityThemeService _theme;
    private readonly IDeckRepository _decks;
    private readonly IPrintingService _printings;
    private readonly IDeckVersionControlService _versionControl;
    private readonly IDeckBranchService _branches;
    private readonly SemaphoreSlim _saveLock = new(1, 1);

    /// \brief Creates a session with no open deck and applies the Colorless theme.
    /// \param theme The identity theme service.
    /// \param decks The deck library every change is saved to.
    /// \param printings The printing catalog (a new deck lists its Commanders with their newest printing).
    /// \param versionControl The deck history (initial commit, HEAD, commits).
    /// \param branches The branches of the decks.
    public DeckSession(IColorIdentityThemeService theme, IDeckRepository decks, IPrintingService printings, IDeckVersionControlService versionControl, IDeckBranchService branches)
    {
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(decks);
        ArgumentNullException.ThrowIfNull(printings);
        ArgumentNullException.ThrowIfNull(versionControl);
        ArgumentNullException.ThrowIfNull(branches);
        _theme = theme;
        _decks = decks;
        _printings = printings;
        _versionControl = versionControl;
        _branches = branches;
        _theme.Apply(EffectiveColorIdentity);
    }

    /// \brief Raised after the open deck or any of its content changed.
    public event EventHandler? Changed;

    /// \brief Raised when a save fails or succeeds again (SaveError changed).
    public event EventHandler? SaveErrorChanged;

    /// \brief Gets the open deck, or null before a Commander is chosen.
    public Deck? Deck { get; private set; }

    /// \brief Gets the library identifier of the open deck.
    public Guid? DeckId { get; private set; }

    /// \brief Gets the display name of the open deck.
    public string? DeckName { get; private set; }

    /// \brief Gets the open deck's wins and losses at your table.
    public GameRecord Record { get; private set; }

    /// \brief Gets the HEAD commit of the open deck's current branch, or null when no deck is open.
    public DeckCommit? Head { get; private set; }

    /// \brief Gets the branch the open deck is on, or null when no deck is open.
    public string? CurrentBranch { get; private set; }

    /// \brief Gets whether the open deck differs from HEAD (a change undone by hand is no change).
    public bool HasUncommittedChanges { get; private set; }

    /// \brief Gets the save started by the last change (completed when nothing is being saved).
    public Task PendingSave { get; private set; } = Task.CompletedTask;

    /// \brief Gets why the last save failed, or null when the deck is saved.
    public string? SaveError { get; private set; }

    /// \brief Gets the effective identity of the open deck; Colorless when no deck is open.
    public ColorIdentity EffectiveColorIdentity => Deck?.EffectiveColorIdentity ?? ColorIdentity.Parse(string.Empty);

    /// \brief Starts a new deck led by the chosen Commander(s); it is saved right away.
    /// \details Each Commander is also a card of the deck (Commander zone) in its cheapest printing;
    ///          a Commander without any known printing leads the deck without being listed.
    /// \param name The deck name (trimmed).
    /// \param primary The primary Commander.
    /// \param secondary The second Commander, which must pair with the primary one.
    public async Task CreateDeckAsync(string name, CardSearchResult primary, CardSearchResult? secondary)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var deck = CommanderPairing.CreateDeck(primary, secondary);
        foreach (var commander in new[] { primary, secondary }.OfType<CardSearchResult>())
        {
            if (CheapestPrinting.Of(await _printings.GetPrintingsForCardAsync(Guid.Parse(commander.OracleId))) is { } cheapest)
            {
                deck.AddCard(commander.OracleId, cheapest.ScryfallId.ToString("D"), DeckZone.Commander, oracleCard: OracleCard.From(commander));
            }
        }

        await StartAsync(name, deck);
    }

    /// \brief Commits the open deck with a message; HEAD moves and the Commit button turns off.
    /// \param message The commit message (mandatory).
    /// \exception ArgumentException The message is blank.
    /// \exception InvalidOperationException Nothing changed since HEAD.
    public async Task CommitAsync(string message)
    {
        Head = await _versionControl.CommitChangesAsync(DeckId!.Value, RequireDeck(), message);
        NotifyAndSave();
    }

    /// \brief Lists the history of the open deck, HEAD first (empty when no deck is open).
    public async Task<IReadOnlyList<DeckCommit>> GetHistoryAsync() =>
        DeckId is { } id ? await _versionControl.GetHistoryAsync(id) : [];

    /// \brief Puts a commit into the open deck (history kept; the change is ready to commit).
    public async Task RestoreCommitAsync(string commitId)
    {
        await _versionControl.RestoreAsync(DeckId!.Value, RequireDeck(), commitId);
        NotifyAndSave();
    }

    /// \brief Moves HEAD back to a commit, deleting the newer ones; the open deck becomes that commit.
    public async Task HardResetAsync(string commitId)
    {
        Head = await _versionControl.HardResetAsync(DeckId!.Value, RequireDeck(), commitId);
        NotifyAndSave();
    }

    /// \brief Deletes a commit of the open deck; the deck itself is untouched (deleting HEAD leaves its changes uncommitted).
    public async Task DeleteCommitAsync(string commitId)
    {
        Head = await _versionControl.DeleteCommitAsync(DeckId!.Value, commitId);
        RefreshUncommittedChanges();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// \brief Puts one card of the open deck back to its state in a commit.
    public async Task RestoreCardAsync(string commitId, string oracleId)
    {
        await _versionControl.RestoreCardAsync(DeckId!.Value, RequireDeck(), commitId, oracleId);
        NotifyAndSave();
    }

    /// \brief Computes what the open deck changes compared with a commit (null when no deck is open).
    public DeckDiffResult? DiffWithWorkingCopy(DeckCommit commit) =>
        Deck is { } deck ? _versionControl.DiffWith(commit, deck) : null;

    /// \brief Computes what a commit changed compared with its parent.
    public DeckDiffResult DiffWithParent(DeckCommit commit, IReadOnlyList<DeckCommit> history) =>
        _versionControl.DiffWithParent(commit, history);

    /// \brief Picks the commit a card of a commit's own diff is restored from, or null when there is nothing to restore.
    public DeckCommit? RestoreSourceOf(DeckCommit commit, IReadOnlyList<DeckCommit> history, string oracleId) =>
        Deck is { } deck ? _versionControl.RestoreSourceOf(commit, history, deck, oracleId) : null;

    /// \brief Lists the branches of the open deck, main first (empty when no deck is open).
    public async Task<IReadOnlyList<DeckBranch>> ListBranchesAsync() =>
        DeckId is { } id ? await _branches.ListAsync(id) : [];

    /// \brief Computes what changes going from the open deck to the last commit of a branch.
    public DeckDiffResult CompareWithBranch(DeckBranch branch) => _branches.Compare(RequireDeck(), branch);

    /// \brief Creates a branch from the open deck, uncommitted changes included, and moves onto it.
    public async Task CreateBranchAsync(string name)
    {
        CurrentBranch = await _branches.CreateAsync(DeckId!.Value, RequireDeck(), name);
        NotifyAndSave();
    }

    /// \brief Moves the open deck onto another branch; the uncommitted changes wait on the branch left.
    public async Task SwitchBranchAsync(string name)
    {
        Head = await _branches.SwitchAsync(DeckId!.Value, RequireDeck(), name);
        CurrentBranch = name;
        NotifyAndSave();
    }

    /// \brief Deletes a branch the open deck is not on.
    public Task DeleteBranchAsync(string name) => _branches.DeleteAsync(DeckId!.Value, name);

    /// \brief Prepares the merge of a branch into the current one.
    public Task<DeckMerge> PlanMergeAsync(string name) => _branches.PlanMergeAsync(DeckId!.Value, RequireDeck(), name);

    /// \brief Merges a branch into the current one; the open deck becomes the result.
    /// \param name The branch to merge.
    /// \param takeTheirs The conflicting cards to take from it.
    public async Task MergeBranchAsync(string name, IEnumerable<string> takeTheirs)
    {
        Head = await _branches.MergeAsync(DeckId!.Value, RequireDeck(), name, takeTheirs);
        NotifyAndSave();
    }

    private Deck RequireDeck() => Deck ?? throw new InvalidOperationException("Open a deck first.");

    /// \brief Opens an imported deck as a new deck of the library; it is saved right away.
    /// \param name The deck name (trimmed).
    /// \param deck The imported deck.
    public Task ImportDeckAsync(string name, Deck deck)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(deck);
        return StartAsync(name, deck);
    }

    /// \brief Opens a brand-new deck (clean), starts its main branch with the initial commit and saves it.
    private async Task StartAsync(string name, Deck deck)
    {
        deck.MarkAsClean();
        var id = Guid.NewGuid();
        var head = await _versionControl.InitializeAsync(id, deck);
        SetOpenDeck(deck, id, name.Trim(), head, DeckVersionControlService.MainBranch);
        PendingSave = SaveAsync(DeckId!.Value, DeckName!, Deck!);
    }

    /// \brief Opens a deck of the library (nothing is saved: opening is not a change).
    /// \details A deck saved before version control existed gets its initial commit now.
    /// \param saved The deck loaded from the library.
    public async Task OpenAsync(SavedDeck saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        var head = await _versionControl.InitializeAsync(saved.Id, saved.Deck);
        SetOpenDeck(saved.Deck, saved.Id, saved.Name, head, await _branches.GetCurrentAsync(saved.Id), saved.Record);
    }

    /// \brief Replaces the open deck's win/loss record and saves it; the deck itself does not change (not dirty, not versioned).
    /// \param change Gives the new record from the current one.
    public async Task ChangeRecordAsync(Func<GameRecord, GameRecord> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        var id = DeckId ?? throw new InvalidOperationException("Open a deck first.");
        Record = change(Record);
        Changed?.Invoke(this, EventArgs.Empty);
        await SaveUnderLockAsync(() => _decks.SaveRecordAsync(id, Record));
    }

    /// \brief Closes the open deck (back to the Home); the theme returns to Colorless.
    public void Close() => SetOpenDeck(null, null, null, null, null);

    /// \brief Renames the open deck and saves it; the name is library data, so the deck does not become dirty.
    /// \param name The new name (trimmed).
    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _ = Deck ?? throw new InvalidOperationException("Open a deck first.");
        DeckName = name.Trim();
        NotifyAndSave();
    }

    /// \brief Adds one copy of a card, in the given printing, to the Mainboard of the open deck.
    /// \param card The catalog card.
    /// \param printing The printing to add (usually the latest).
    /// \param count How many copies to add (one change, one save).
    public void AddToMainboard(CardSearchResult card, CardPrinting printing, int count = 1) =>
        Add(card, printing, DeckZone.Mainboard, count);

    /// \brief Adds copies of a card, in the given printing, to a zone of the open deck.
    /// \param card The catalog card.
    /// \param printing The printing to add.
    /// \param zone The zone.
    /// \param count How many copies to add (one change, one save).
    public void Add(CardSearchResult card, CardPrinting printing, DeckZone zone, int count = 1)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(printing);
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        var printingId = printing.ScryfallId.ToString("D");
        Edit(deck =>
        {
            deck.AddCard(card.OracleId, printingId, zone, oracleCard: OracleCard.From(card));
            if (count > 1)
            {
                deck.AddCopies(printingId, count - 1, zone);
            }
        });
    }

    /// \brief Applies a change to the open deck and notifies every view.
    /// \param change The deck operation (move, quantity, printing, tag...).
    public void Edit(Action<Deck> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        change(Deck ?? throw new InvalidOperationException("Open a deck first."));
        NotifyAndSave();
    }

    private void SetOpenDeck(Deck? deck, Guid? id, string? name, DeckCommit? head, string? branch, GameRecord record = default)
    {
        Record = record;
        Deck = deck;
        DeckId = id;
        DeckName = name;
        Head = head;
        CurrentBranch = branch;
        RefreshUncommittedChanges();
        _theme.Apply(EffectiveColorIdentity);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshUncommittedChanges() =>
        HasUncommittedChanges = Deck is not null && Head is not null && !_versionControl.DiffWith(Head, Deck).IsEmpty;

    private void NotifyAndSave()
    {
        RefreshUncommittedChanges();
        Changed?.Invoke(this, EventArgs.Empty);
        PendingSave = SaveAsync(DeckId!.Value, DeckName!, Deck!);
    }

    private Task SaveAsync(Guid id, string name, Deck deck) => SaveUnderLockAsync(() => _decks.SaveAsync(id, name, deck));

    /// \brief Saves one change at a time; a failure is reported through SaveError, never thrown.
    private async Task SaveUnderLockAsync(Func<Task> save)
    {
        await _saveLock.WaitAsync();
        try
        {
            await save();
            SetSaveError(null);
        }
        catch (Exception exception)
        {
            SetSaveError($"Saving the deck failed: {exception.Message}");
        }
        finally
        {
            _saveLock.Release();
        }
    }

    private void SetSaveError(string? error)
    {
        if (SaveError != error)
        {
            SaveError = error;
            SaveErrorChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
