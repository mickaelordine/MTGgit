using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The deck builder page: header (deck name, Commanders), card search, preview and zones of the open deck.
/// \details The Commanders are chosen when the deck is created and cannot be changed here.
public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly DeckSession _session;
    private readonly IDialogService _dialogs;
    private readonly Func<ExportDeckViewModel> _createExportDeck;
    private readonly Func<HistoryViewModel> _createHistory;
    private readonly Func<BulkEditViewModel> _createBulkEdit;
    private readonly Func<BranchesViewModel> _createBranches;
    private readonly ICardLegalitySource _legality;
    private readonly IPrintingService _printings;
    private long _legalityVersion;
    private long _deckPriceVersion;
    private Guid? _previewedDeckId;

    /// \brief Creates the deck builder view model.
    /// \param session The open-deck session shared by every panel.
    /// \param preview The hovered-card preview panel.
    /// \param cardSearch The card search.
    /// \param zones The zone tabs of the open deck.
    /// \param tagEditor The tag editor of the selected card.
    /// \param dialogs Opens the export and history windows and asks the commit message.
    /// \param createExportDeck Creates the export dialog.
    /// \param createHistory Creates the history window.
    /// \param createBulkEdit Creates the bulk-edit dialog.
    /// \param printings Gives the prices of the deck's printings.
    /// \param links The links that take the deck to a site (EDH Power Level).
    /// \param info The Info section (colors, curve, land-drop odds).
    /// \param similar The Similar section (cards with a similar text).
    /// \param scryLens The ScryLens section (similar cards that fit the deck, by the ScryLens model).
    /// \param suggested The Suggested section (cards for the whole deck, by the ScryLens model, and its search).
    /// \param analysis The Analysis section (bracket, roles, gaps and combos, by ScryLens).
    /// \param createBranches Creates the branches dialog.
    /// \param legality Tells the cards that cannot be played in Commander.
    public MainWindowViewModel(
        DeckSession session,
        CardPreviewViewModel preview,
        CardSearchViewModel cardSearch,
        DeckZonesViewModel zones,
        TagEditorViewModel tagEditor,
        IDialogService dialogs,
        Func<ExportDeckViewModel> createExportDeck,
        Func<HistoryViewModel> createHistory,
        Func<BulkEditViewModel> createBulkEdit,
        IPrintingService printings,
        DeckLinksViewModel links,
        DeckInfoViewModel info,
        SimilarCardsViewModel similar,
        ScryLensCardsViewModel scryLens,
        SuggestedCardsViewModel suggested,
        DeckAnalysisViewModel analysis,
        Func<BranchesViewModel> createBranches,
        ICardLegalitySource legality)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(cardSearch);
        ArgumentNullException.ThrowIfNull(zones);
        ArgumentNullException.ThrowIfNull(tagEditor);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(createExportDeck);
        ArgumentNullException.ThrowIfNull(createHistory);
        ArgumentNullException.ThrowIfNull(createBulkEdit);
        ArgumentNullException.ThrowIfNull(printings);
        ArgumentNullException.ThrowIfNull(links);
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(similar);
        ArgumentNullException.ThrowIfNull(scryLens);
        ArgumentNullException.ThrowIfNull(suggested);
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(createBranches);
        ArgumentNullException.ThrowIfNull(legality);
        _createBranches = createBranches;
        _legality = legality;
        Info = info;
        Similar = similar;
        ScryLens = scryLens;
        Suggested = suggested;
        Analysis = analysis;
        Analysis.SearchRequested += (_, search) =>
        {
            Suggested.Prepare(search);
            SelectedSection = Suggested;
            Suggested.Open(); // it may have been the section shown already
        };
        _session = session;
        _dialogs = dialogs;
        _createExportDeck = createExportDeck;
        _createHistory = createHistory;
        _createBulkEdit = createBulkEdit;
        _printings = printings;
        Links = links;
        Preview = preview;
        CardSearch = cardSearch;
        Zones = zones;
        Find = new DeckFindViewModel(zones);
        TagEditor = tagEditor;
        Zones.Tabs.CollectionChanged += (_, _) => RefreshSections();
        Zones.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DeckZonesViewModel.SelectedTab) && Zones.SelectedTab is { } tab)
            {
                SelectedSection = tab;
            }
        };
        RefreshSections();
        _session.Changed += (_, _) => OnDeckChanged();
        // The card being tagged stays in the preview while the Add Tag popup is open.
        TagEditor.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TagEditorViewModel.IsOpen) && TagEditor is { IsOpen: true, SelectedEntry: { } entry })
            {
                PreviewUpdate = Preview.ShowEntryCommand.ExecuteAsync(entry);
            }
        };
        _session.SaveErrorChanged += (_, _) => OnPropertyChanged(nameof(SaveError));
    }

    /// \brief Gets the latest preview change made by the builder itself (e.g. opening Add Tag).
    public Task PreviewUpdate { get; private set; } = Task.CompletedTask;

    /// \brief Shows a hovered deck row in the preview, unless the Add Tag popup is open (its card stays shown) or a card
    ///        is locked in the preview.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task HoverEntryAsync(DeckCardEntry? entry) =>
        TagEditor.IsOpen || LockedEntry is not null ? Task.CompletedTask : Preview.ShowEntryCommand.ExecuteAsync(entry);

    /// \brief Shows a hovered search result in the preview, unless a card is locked in the preview.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task HoverSearchResultAsync(CardSearchResult? card) =>
        LockedEntry is not null ? Task.CompletedTask : Preview.ShowSearchResultCommand.ExecuteAsync(card);

    /// \brief Gets the card locked in the preview by a click on its row (hovering other cards does not replace it), or null.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FindSimilarCommand), nameof(FindWithScryLensCommand))]
    private DeckCardEntry? _lockedEntry;

    /// \brief Locks the preview on a clicked card row; a click on another row moves the lock, a click on the locked row
    ///        unlocks it.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task LockEntryAsync(DeckCardEntry? entry)
    {
        if (entry is not null && ReferenceEquals(entry, LockedEntry))
        {
            LockedEntry = null;
            return Task.CompletedTask;
        }

        LockedEntry = entry;
        return entry is null ? Task.CompletedTask : Preview.ShowEntryCommand.ExecuteAsync(entry);
    }

    /// \brief Unlocks the preview (a click anywhere but on a card row or on the flip button); the card stays shown
    ///        until another one is hovered.
    [RelayCommand]
    private void UnlockPreview() => LockedEntry = null;

    private bool CanFindSimilar() => LockedEntry is not null;

    /// \brief Opens the Similar section on the locked card; the preview is unlocked, so hovering the results shows them.
    [RelayCommand(CanExecute = nameof(CanFindSimilar), AllowConcurrentExecutions = true)]
    private Task FindSimilarAsync() => OpenForLockedCard(Similar, Similar.ShowAsync);

    /// \brief Opens the ScryLens section on the locked card, like Find similar.
    [RelayCommand(CanExecute = nameof(CanFindSimilar), AllowConcurrentExecutions = true)]
    private Task FindWithScryLensAsync() => OpenForLockedCard(ScryLens, ScryLens.ShowAsync);

    private Task OpenForLockedCard(object section, Func<DeckCardEntry, Task> show)
    {
        if (LockedEntry is not { } entry)
        {
            return Task.CompletedTask;
        }

        LockedEntry = null;
        if (!Sections.Contains(section))
        {
            Sections.Add(section);
        }

        SelectedSection = section;
        return show(entry);
    }

    /// \brief Closes the Similar section and shows the last zone again.
    [RelayCommand]
    private void CloseSimilar() => Close(Similar);

    /// \brief Closes the ScryLens section and shows the last zone again.
    [RelayCommand]
    private void CloseScryLens() => Close(ScryLens);

    private void Close(object section)
    {
        SelectedSection = Zones.SelectedTab;
        Sections.Remove(section);
    }

    /// \brief Raised when the user goes back to the deck list.
    public event EventHandler? BackRequested;

    /// \brief Raised when the user opens the playtest table of the open deck.
    public event EventHandler? PlaytestRequested;

    /// \brief Opens the playtest table (goldfish the open deck).
    [RelayCommand]
    private void Playtest() => PlaytestRequested?.Invoke(this, EventArgs.Empty);

    /// \brief Shows the Commander in the preview when another deck is opened (edits of the open deck keep the card shown).
    private void ShowCommanderOfANewlyOpenedDeck()
    {
        if (_session.DeckId == _previewedDeckId)
        {
            return;
        }

        _previewedDeckId = _session.DeckId;
        if (_session.Deck?.Entries.FirstOrDefault(entry => entry.Zone == DeckZone.Commander) is { } commander)
        {
            PreviewUpdate = Preview.ShowEntryCommand.ExecuteAsync(commander);
        }
    }

    /// \brief Gets the links that take the deck to a site.
    public DeckLinksViewModel Links { get; }

    /// \brief Gets the zone tabs of the open deck.
    public DeckZonesViewModel Zones { get; }

    /// \brief Gets Find in deck (Ctrl+F) over the shown tab.
    public DeckFindViewModel Find { get; }

    /// \brief Gets the tag editor of the selected card.
    public TagEditorViewModel TagEditor { get; }

    /// \brief Gets the card search.
    public CardSearchViewModel CardSearch { get; }

    /// \brief Gets the hovered-card preview panel.
    public CardPreviewViewModel Preview { get; }

    /// \brief Gets whether a deck is open.
    public bool HasDeck => _session.Deck is not null;

    /// \brief Gets the name of the open deck (header title).
    public string? DeckName => _session.DeckName;

    /// \brief Gets the Commander names ("A + B").
    public string CommanderNames => _session.Deck is { } deck
        ? CommanderTitle.Join(deck.Commanders.Select(commander => commander.Name))
        : string.Empty;

    /// \brief Gets the name of the deck's color identity (e.g. "Azorius").
    public string IdentityName => ColorIdentityName.For(_session.EffectiveColorIdentity);

    /// \brief Gets what the open deck costs (footer, "Deck €12.40 · $14.10"), or null while no deck is open.
    [ObservableProperty]
    private string? _deckPriceText;

    /// \brief Gets the latest refresh of DeckPriceText (it reads the printing prices).
    public Task DeckPriceUpdate { get; private set; } = Task.CompletedTask;

    /// \brief Fetches the prices of the deck being played and writes its total.
    private async Task RefreshDeckPriceAsync()
    {
        var version = ++_deckPriceVersion;
        if (_session.Deck is not { } deck)
        {
            DeckPriceText = null;
            return;
        }

        var printings = DeckPrice.PricedEntries(deck)
            .Select(entry => Guid.TryParse(entry.SelectedPrintingScryfallId, out var id) ? id : Guid.Empty)
            .ToArray();
        var prices = await _printings.GetPricesAsync(printings);
        if (version == _deckPriceVersion)
        {
            DeckPriceText = PriceFormat.Deck(DeckPrice.Of(deck, printing =>
                Guid.TryParse(printing, out var id) ? prices.GetValueOrDefault(id) : CardPrice.None));
        }
    }

    /// \brief Gets whether the deck can be played, or what is wrong ("98/100 · 1 banned"); null while unknown.
    [ObservableProperty]
    private string? _legalityText;

    /// \brief Gets the legality with the card names (tool tip).
    [ObservableProperty]
    private string? _legalityDetails;

    /// \brief Gets whether the open deck can be played as it is.
    [ObservableProperty]
    private bool _isDeckLegal;

    /// \brief Gets the latest refresh of the legality (it reads the catalog).
    public Task LegalityUpdate { get; private set; } = Task.CompletedTask;

    /// \brief Checks the open deck; when the catalog cannot be read nothing is shown rather than a wrong answer.
    private async Task RefreshLegalityAsync()
    {
        var version = ++_legalityVersion;
        DeckLegality? legality = null;
        if (_session.Deck is { } deck)
        {
            try
            {
                var bans = await _legality.GetBansAsync(DeckLegality.PlayedEntries(deck).Select(entry => entry.OracleId).Distinct().ToArray());
                legality = DeckLegality.Of(deck, bans);
            }
            catch (Exception)
            {
                // Checked again at the next change.
            }
        }

        if (version == _legalityVersion)
        {
            IsDeckLegal = legality?.IsLegal == true;
            LegalityDetails = legality is null ? null : DeckLegalityText.Details(legality);
            LegalityText = legality is null ? null : DeckLegalityText.Line(legality);
        }
    }

    /// \brief Gets the branch the open deck is on (footer button).
    public string? CurrentBranch => _session.CurrentBranch;

    /// \brief Opens the branches of the open deck.
    [RelayCommand]
    private async Task ShowBranchesAsync()
    {
        var branches = _createBranches();
        await branches.RefreshAsync();
        _dialogs.ShowBranches(branches);
    }

    /// \brief Gets the open deck's record at your table ("3W – 1L · 75%"), or "No games yet".
    public string GameRecordText => _session.Record is { Games: > 0 } record
        ? $"{record.Wins}W – {record.Losses}L · {Math.Round(record.WinRate!.Value * 100, MidpointRounding.AwayFromZero)}%"
        : "No games yet";

    [RelayCommand]
    private Task AddWinAsync() => _session.ChangeRecordAsync(record => record.WithWin());

    [RelayCommand]
    private Task RemoveWinAsync() => _session.ChangeRecordAsync(record => record.WithoutWin());

    [RelayCommand]
    private Task AddLossAsync() => _session.ChangeRecordAsync(record => record.WithLoss());

    [RelayCommand]
    private Task RemoveLossAsync() => _session.ChangeRecordAsync(record => record.WithoutLoss());

    /// \brief Gets why the last automatic save failed, or null (footer).
    public string? SaveError => _session.SaveError;

    /// \brief Gets whether the open deck differs from its last commit (drives the Commit button and its glow).
    public bool HasPendingChanges => _session.HasUncommittedChanges;

    /// \brief Gets why the last commit was refused (e.g. a blank message), or null.
    [ObservableProperty]
    private string? _commitError;

    /// \brief Gets whether the deck name is being edited.
    [ObservableProperty]
    private bool _isRenaming;

    /// \brief Gets or sets the name being typed while renaming.
    [ObservableProperty]
    private string? _draftName;

    /// \brief Gets why the typed name was refused, or null.
    [ObservableProperty]
    private string? _renameError;

    [RelayCommand]
    private void BackToDecks() => BackRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void StartRename()
    {
        DraftName = DeckName;
        RenameError = null;
        IsRenaming = true;
    }

    [RelayCommand]
    private void ConfirmRename()
    {
        if (string.IsNullOrWhiteSpace(DraftName))
        {
            RenameError = "A deck needs a name.";
            return;
        }

        _session.Rename(DraftName);
        IsRenaming = false;
        RenameError = null;
    }

    [RelayCommand]
    private void CancelRename()
    {
        IsRenaming = false;
        RenameError = null;
    }

    /// \brief Shows the open deck as Moxfield or plain text, ready to copy.
    [RelayCommand]
    private async Task ExportAsync()
    {
        var dialog = _createExportDeck();
        await dialog.RefreshAsync();
        _dialogs.ShowExportDeck(dialog);
    }

    /// \brief Gets the Info section of the open deck.
    public DeckInfoViewModel Info { get; }

    /// \brief Gets the Similar section (in the switcher once Find similar was used on the open deck).
    public SimilarCardsViewModel Similar { get; }

    /// \brief Gets the ScryLens section (in the switcher once ScryLens was used on a card of the open deck).
    public ScryLensCardsViewModel ScryLens { get; }

    /// \brief Gets the Suggested section of the open deck.
    public SuggestedCardsViewModel Suggested { get; }

    /// \brief Gets the Analysis section of the open deck.
    public DeckAnalysisViewModel Analysis { get; }

    /// \brief Gets the sections of the switcher: the zone tabs, then Info, Suggested, Analysis and, while open,
    ///        Similar and ScryLens.
    public ObservableCollection<object> Sections { get; } = [];

    /// \brief Gets or sets the section shown: a zone tab (also the selected zone) or one of the other sections.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsZoneShown))]
    private object? _selectedSection;

    /// \brief Gets whether a zone's cards are shown (the card order bar is hidden for the other sections).
    public bool IsZoneShown => SelectedSection is DeckListViewModel;

    partial void OnSelectedSectionChanged(object? value)
    {
        if (value is DeckListViewModel tab)
        {
            Zones.SelectedTab = tab;
        }
        else if (value is DeckInfoViewModel info)
        {
            info.Refresh();
        }
        else if (value is DeckWideSuggestionsViewModel section)
        {
            section.Open();
        }
    }

    /// \brief Rebuilds the sections when the zone tabs change (a deck was opened).
    private void RefreshSections()
    {
        Sections.Clear();
        foreach (var tab in Zones.Tabs)
        {
            Sections.Add(tab);
        }

        if (Zones.Tabs.Count > 0)
        {
            Sections.Add(Info);
            Sections.Add(Suggested);
            Sections.Add(Analysis);
        }

        SelectedSection = Zones.SelectedTab;
    }

    /// \brief Opens the bulk-edit dialog on the zone being shown (add or remove many cards at once as text).
    [RelayCommand]
    private void BulkEdit()
    {
        var dialog = _createBulkEdit();
        dialog.Open(Zones.SelectedTab?.Zone ?? DeckZone.Mainboard);
        _dialogs.ShowBulkEdit(dialog);
    }

    private bool CanCommit() => _session.HasUncommittedChanges;

    /// \brief Asks the commit message and commits the deck; a blank message is refused with an explanation.
    [RelayCommand(CanExecute = nameof(CanCommit))]
    private async Task CommitAsync()
    {
        if (_dialogs.AskText("Commit message", string.Empty) is not { } message)
        {
            return;
        }

        try
        {
            await _session.CommitAsync(message);
            CommitError = null;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            CommitError = exception is ArgumentException ? DeckVersionControlService.MissingMessageError : exception.Message;
        }
    }

    /// \brief Opens the history of the open deck (graph, diffs, rollbacks).
    [RelayCommand]
    private async Task ShowHistoryAsync()
    {
        var history = _createHistory();
        await history.RefreshAsync();
        _dialogs.ShowHistory(history);
    }

    private void OnDeckChanged()
    {
        // The locked card left the deck (removed, or another deck was opened): nothing is locked any more.
        if (LockedEntry is { } locked && _session.Deck?.Entries.Contains(locked) != true)
        {
            LockedEntry = null;
        }

        ShowCommanderOfANewlyOpenedDeck();
        OnPropertyChanged(nameof(HasDeck));
        OnPropertyChanged(nameof(DeckName));
        OnPropertyChanged(nameof(CommanderNames));
        OnPropertyChanged(nameof(IdentityName));
        OnPropertyChanged(nameof(HasPendingChanges));
        OnPropertyChanged(nameof(GameRecordText));
        OnPropertyChanged(nameof(CurrentBranch));
        LegalityUpdate = RefreshLegalityAsync();
        DeckPriceUpdate = RefreshDeckPriceAsync();
        CommitCommand.NotifyCanExecuteChanged();
    }
}
