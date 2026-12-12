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
    private readonly Func<BulkAddViewModel> _createBulkAdd;
    private readonly IPrintingService _printings;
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
    /// \param createBulkAdd Creates the bulk-add dialog.
    /// \param printings Gives the prices of the deck's printings.
    /// \param links The links that take the deck to a site (EDH Power Level).
    public MainWindowViewModel(
        DeckSession session,
        CardPreviewViewModel preview,
        CardSearchViewModel cardSearch,
        DeckZonesViewModel zones,
        TagEditorViewModel tagEditor,
        IDialogService dialogs,
        Func<ExportDeckViewModel> createExportDeck,
        Func<HistoryViewModel> createHistory,
        Func<BulkAddViewModel> createBulkAdd,
        IPrintingService printings,
        DeckLinksViewModel links)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(cardSearch);
        ArgumentNullException.ThrowIfNull(zones);
        ArgumentNullException.ThrowIfNull(tagEditor);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(createExportDeck);
        ArgumentNullException.ThrowIfNull(createHistory);
        ArgumentNullException.ThrowIfNull(createBulkAdd);
        ArgumentNullException.ThrowIfNull(printings);
        ArgumentNullException.ThrowIfNull(links);
        _session = session;
        _dialogs = dialogs;
        _createExportDeck = createExportDeck;
        _createHistory = createHistory;
        _createBulkAdd = createBulkAdd;
        _printings = printings;
        Links = links;
        Preview = preview;
        CardSearch = cardSearch;
        Zones = zones;
        Find = new DeckFindViewModel(zones);
        TagEditor = tagEditor;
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

    /// \brief Shows a hovered deck row in the preview, unless the Add Tag popup is open (its card stays shown).
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task HoverEntryAsync(DeckCardEntry? entry) =>
        TagEditor.IsOpen ? Task.CompletedTask : Preview.ShowEntryCommand.ExecuteAsync(entry);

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

    /// \brief Opens the bulk-add dialog on the zone being shown (paste a list, e.g. from EDHREC, to fill it).
    [RelayCommand]
    private void BulkAdd()
    {
        var dialog = _createBulkAdd();
        dialog.Zone = Zones.SelectedTab?.Zone ?? DeckZone.Mainboard;
        _dialogs.ShowBulkAdd(dialog);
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
        ShowCommanderOfANewlyOpenedDeck();
        OnPropertyChanged(nameof(HasDeck));
        OnPropertyChanged(nameof(DeckName));
        OnPropertyChanged(nameof(CommanderNames));
        OnPropertyChanged(nameof(IdentityName));
        OnPropertyChanged(nameof(HasPendingChanges));
        OnPropertyChanged(nameof(GameRecordText));
        DeckPriceUpdate = RefreshDeckPriceAsync();
        CommitCommand.NotifyCanExecuteChanged();
    }
}
