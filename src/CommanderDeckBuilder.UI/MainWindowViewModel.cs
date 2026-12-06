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

    /// \brief Creates the deck builder view model.
    /// \param session The open-deck session shared by every panel.
    /// \param preview The hovered-card preview panel.
    /// \param cardSearch The card search.
    /// \param zones The zone tabs of the open deck.
    /// \param tagEditor The tag editor of the selected card.
    /// \param dialogs Opens the export and history windows and asks the commit message.
    /// \param createExportDeck Creates the export dialog.
    /// \param createHistory Creates the history window.
    public MainWindowViewModel(
        DeckSession session,
        CardPreviewViewModel preview,
        CardSearchViewModel cardSearch,
        DeckZonesViewModel zones,
        TagEditorViewModel tagEditor,
        IDialogService dialogs,
        Func<ExportDeckViewModel> createExportDeck,
        Func<HistoryViewModel> createHistory)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(cardSearch);
        ArgumentNullException.ThrowIfNull(zones);
        ArgumentNullException.ThrowIfNull(tagEditor);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(createExportDeck);
        ArgumentNullException.ThrowIfNull(createHistory);
        _session = session;
        _dialogs = dialogs;
        _createExportDeck = createExportDeck;
        _createHistory = createHistory;
        Preview = preview;
        CardSearch = cardSearch;
        Zones = zones;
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

    /// \brief Gets the zone tabs of the open deck.
    public DeckZonesViewModel Zones { get; }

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
        OnPropertyChanged(nameof(HasDeck));
        OnPropertyChanged(nameof(DeckName));
        OnPropertyChanged(nameof(CommanderNames));
        OnPropertyChanged(nameof(IdentityName));
        OnPropertyChanged(nameof(HasPendingChanges));
        CommitCommand.NotifyCanExecuteChanged();
    }
}
