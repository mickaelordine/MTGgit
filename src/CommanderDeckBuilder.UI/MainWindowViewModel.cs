using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The deck editor window: header with the Commander slots, and the panels of the open deck.
public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly DeckSession _session;

    /// \brief Creates the main window view model.
    /// \param session The open-deck session shared by every panel.
    /// \param search The card search service.
    /// \param preview The hovered-card preview panel.
    /// \param cardSearch The top card search bar.
    /// \param zones The zone tabs of the open deck.
    /// \param tagEditor The tag editor of the selected card.
    /// \param settings The application settings (base theme).
    /// \param catalogSync The startup Scryfall catalog sync shown in the footer.
    public MainWindowViewModel(
        DeckSession session,
        ICardSearchService search,
        CardPreviewViewModel preview,
        CardSearchViewModel cardSearch,
        DeckZonesViewModel zones,
        TagEditorViewModel tagEditor,
        SettingsViewModel settings,
        CatalogSyncViewModel catalogSync)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(cardSearch);
        ArgumentNullException.ThrowIfNull(zones);
        ArgumentNullException.ThrowIfNull(tagEditor);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(catalogSync);
        _session = session;
        Preview = preview;
        CardSearch = cardSearch;
        Zones = zones;
        TagEditor = tagEditor;
        Settings = settings;
        CatalogSync = catalogSync;
        PrimaryCommander = new CommanderSlotViewModel(search, SelectPrimaryCommander);
        SecondaryCommander = new CommanderSlotViewModel(search, session.SelectSecondaryCommander, session.IsValidSecondCommander);
        _session.Changed += (_, _) => OnDeckChanged();
    }

    /// \brief Gets the primary Commander slot.
    public CommanderSlotViewModel PrimaryCommander { get; }

    /// \brief Gets the second Commander slot (Partner, Background, Doctor's companion).
    public CommanderSlotViewModel SecondaryCommander { get; }

    /// \brief Gets whether the primary Commander allows a second Commander.
    public bool IsSecondCommanderAvailable => _session.CanHaveSecondCommander;

    /// \brief Gets the zone tabs of the open deck.
    public DeckZonesViewModel Zones { get; }

    /// \brief Gets the application settings.
    public SettingsViewModel Settings { get; }

    /// \brief Gets the Scryfall catalog sync state (footer).
    public CatalogSyncViewModel CatalogSync { get; }

    /// \brief Gets the tag editor of the selected card.
    public TagEditorViewModel TagEditor { get; }

    /// \brief Gets the top card search bar.
    public CardSearchViewModel CardSearch { get; }

    /// \brief Gets the hovered-card preview panel.
    public CardPreviewViewModel Preview { get; }

    /// \brief Gets whether a deck is open.
    public bool HasDeck => _session.Deck is not null;

    /// \brief Gets the header title: the Commander names, or an invitation to choose one.
    public string HeaderTitle => _session.Deck is { } deck
        ? string.Join(" + ", new[] { deck.PrimaryCommander.Name, deck.SecondaryCommander?.Name }.OfType<string>())
        : "Choose a Commander";

    /// \brief Gets the name of the deck's color identity (e.g. "Azorius").
    public string IdentityName => ColorIdentityName.For(_session.EffectiveColorIdentity);

    /// \brief Gets whether the open deck has changes not yet committed (drives the Commit button glow).
    /// \details Bound to Deck.IsDirty until the version-control engine (#8) provides HasUncommittedChanges.
    public bool HasPendingChanges => _session.Deck?.IsDirty == true;

    /// \brief Commit is disabled until the version-control engine (#8) exists.
    private static bool CanCommit() => false;

    [RelayCommand(CanExecute = nameof(CanCommit))]
    private void Commit()
    {
    }

    [RelayCommand]
    private void RemoveSecondCommander()
    {
        _session.RemoveSecondaryCommander();
        SecondaryCommander.Clear();
    }

    private void SelectPrimaryCommander(CardSearchResult commander)
    {
        _session.SelectPrimaryCommander(commander);
        if (_session.SecondaryCommanderCard is null)
        {
            SecondaryCommander.Clear();
        }
    }

    private void OnDeckChanged()
    {
        OnPropertyChanged(nameof(HasDeck));
        OnPropertyChanged(nameof(IsSecondCommanderAvailable));
        OnPropertyChanged(nameof(HeaderTitle));
        OnPropertyChanged(nameof(IdentityName));
        OnPropertyChanged(nameof(HasPendingChanges));
    }
}
