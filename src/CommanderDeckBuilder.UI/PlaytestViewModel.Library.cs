using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The library menu of the playtest table (the actions that take an amount) and the card viewer: a list of
/// cards opened over the table (top of the library, scry, search, graveyard, exile), read again from every new state.
public sealed partial class PlaytestViewModel
{
    private ViewerMode _viewerMode;
    private int _viewerCount;

    /// \brief What the card viewer shows.
    private enum ViewerMode
    {
        Closed,
        TopOfLibrary,
        Scry,
        LibrarySearch,
        Graveyard,
        Exile,
    }

    /// \brief Gets whether the card viewer is open.
    public bool IsViewerOpen => _viewerMode != ViewerMode.Closed;

    /// \brief Gets the cards of the viewer.
    public IReadOnlyList<PlaytestCardView> Viewer => _viewerMode switch
    {
        ViewerMode.TopOfLibrary or ViewerMode.Scry => Views(State.Peek(_viewerCount)),
        ViewerMode.LibrarySearch => Views(State.SearchLibrary()),
        ViewerMode.Graveyard => Graveyard,
        ViewerMode.Exile => Exile,
        _ => [],
    };

    /// \brief Gets or sets how many cards the library actions use (draw N, mill N, look at / scry the top N).
    [ObservableProperty]
    private int _libraryAmount = 1;

    /// \brief Draws the chosen amount of cards.
    [RelayCommand]
    private void DrawMany() => Show(State.Draw(Amount));

    /// \brief Mills the chosen amount of cards (top of the library to the graveyard).
    [RelayCommand]
    private void Mill() => Show(State.Mill(Amount));

    /// \brief Looks at the chosen amount of cards on top of the library, in order.
    [RelayCommand]
    private void Peek() => OpenViewer(ViewerMode.TopOfLibrary);

    /// \brief Gets whether the viewer is a scry: click the cards that go to the bottom, then confirm.
    public bool IsScrying => _viewerMode == ViewerMode.Scry;

    /// \brief Scries the chosen amount of cards (not while the opening hand is chosen: its marks are the mulligan's).
    [RelayCommand]
    private void Scry()
    {
        if (!IsChoosingHand)
        {
            OpenViewer(ViewerMode.Scry);
        }
    }

    /// \brief Ends the scry: the marked cards go to the bottom, the others stay on top in their order.
    [RelayCommand]
    private void ConfirmScry()
    {
        var seen = State.Peek(_viewerCount).Select(card => card.InstanceId).ToArray();
        var bottom = seen.Where(_markedForBottom.Contains).ToArray();
        _viewerMode = ViewerMode.Closed;
        Show(State.Scry(seen.Except(bottom), bottom));
    }

    /// \brief Gets whether the viewer is a library search: each card can be taken into the hand.
    public bool IsSearching => _viewerMode == ViewerMode.LibrarySearch;

    /// \brief Searches the library: every card, by name.
    [RelayCommand]
    private void Search() => OpenViewer(ViewerMode.LibrarySearch);

    /// \brief Takes the card found by the search into the hand, then shuffles the library.
    [RelayCommand]
    private void TakeToHand(PlaytestCardView? card)
    {
        if (card is not null)
        {
            _viewerMode = ViewerMode.Closed;
            Show(State.TakeFromLibrary(card.Card.InstanceId, PlaytestZone.Hand));
        }
    }

    /// \brief Opens the list of the graveyard (its cards keep their context menu).
    [RelayCommand]
    private void ShowGraveyard() => OpenViewer(ViewerMode.Graveyard);

    /// \brief Opens the list of exile.
    [RelayCommand]
    private void ShowExile() => OpenViewer(ViewerMode.Exile);

    /// \brief Gets or sets whether the library panel (N, Draw N, Look at N, Mill N, Scry N) is open;
    /// any table action closes it.
    [ObservableProperty]
    private bool _isLibraryPanelOpen;

    /// \brief Opens the library panel (right click on the library).
    [RelayCommand]
    private void OpenLibraryPanel() => IsLibraryPanelOpen = true;

    /// \brief Closes the card viewer.
    [RelayCommand]
    private void CloseViewer() => OpenViewer(ViewerMode.Closed);

    /// \brief Gets the amount of the library actions (at least 1).
    private int Amount => Math.Max(1, LibraryAmount);

    /// \brief Opens (or closes) the viewer; the marks of a scry start and end with it, the mulligan's stay.
    private void OpenViewer(ViewerMode mode)
    {
        if (IsScrying || mode == ViewerMode.Scry)
        {
            _markedForBottom.Clear();
        }

        _viewerMode = mode;
        _viewerCount = Amount;
        IsLibraryPanelOpen = false;
        OnPropertyChanged(string.Empty);
        KeepCommand.NotifyCanExecuteChanged();
    }
}
