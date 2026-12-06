using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The deck builder page: header (deck name, Commanders), card search, preview and zones of the open deck.
/// \details The Commanders are chosen when the deck is created and cannot be changed here.
public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly DeckSession _session;

    /// \brief Creates the deck builder view model.
    /// \param session The open-deck session shared by every panel.
    /// \param preview The hovered-card preview panel.
    /// \param cardSearch The card search.
    /// \param zones The zone tabs of the open deck.
    /// \param tagEditor The tag editor of the selected card.
    public MainWindowViewModel(
        DeckSession session,
        CardPreviewViewModel preview,
        CardSearchViewModel cardSearch,
        DeckZonesViewModel zones,
        TagEditorViewModel tagEditor)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(cardSearch);
        ArgumentNullException.ThrowIfNull(zones);
        ArgumentNullException.ThrowIfNull(tagEditor);
        _session = session;
        Preview = preview;
        CardSearch = cardSearch;
        Zones = zones;
        TagEditor = tagEditor;
        _session.Changed += (_, _) => OnDeckChanged();
        _session.SaveErrorChanged += (_, _) => OnPropertyChanged(nameof(SaveError));
    }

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

    /// \brief Gets whether the open deck has changes not yet committed (drives the Commit button glow).
    /// \details Bound to Deck.IsDirty until the version-control engine (#8) provides HasUncommittedChanges.
    public bool HasPendingChanges => _session.Deck?.IsDirty == true;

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

    /// \brief Commit is disabled until the version-control engine (#8) exists.
    private static bool CanCommit() => false;

    [RelayCommand(CanExecute = nameof(CanCommit))]
    private void Commit()
    {
    }

    private void OnDeckChanged()
    {
        OnPropertyChanged(nameof(HasDeck));
        OnPropertyChanged(nameof(DeckName));
        OnPropertyChanged(nameof(CommanderNames));
        OnPropertyChanged(nameof(IdentityName));
        OnPropertyChanged(nameof(HasPendingChanges));
    }
}
