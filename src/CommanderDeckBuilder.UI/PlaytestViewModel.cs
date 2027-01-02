using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Windows.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The playtest table: shows a solo game of the open deck and turns every click into a Core action.
/// \details No game rule lives here: each command calls one PlaytestState action and shows the new state.
public sealed partial class PlaytestViewModel : ObservableObject
{
    private readonly IPlaytestSeedSource _seeds;
    private readonly IPrintingService _printings;
    private readonly IImageCacheService _images;
    private readonly IDeckTokenCatalog _tokens;
    private readonly HashSet<int> _markedForBottom = [];
    private readonly HashSet<int> _selected = [];
    private IReadOnlyDictionary<string, string> _imagePaths = new Dictionary<string, string>();
    private IReadOnlyDictionary<string, string> _backImagePaths = new Dictionary<string, string>();

    /// \brief Creates the table.
    /// \param seeds Picks the seed of each new game.
    /// \param printings Finds the image of each printing of the deck.
    /// \param images The local image cache.
    /// \param tokens Finds the tokens the deck can make.
    public PlaytestViewModel(IPlaytestSeedSource seeds, IPrintingService printings, IImageCacheService images, IDeckTokenCatalog tokens)
    {
        ArgumentNullException.ThrowIfNull(seeds);
        ArgumentNullException.ThrowIfNull(printings);
        ArgumentNullException.ThrowIfNull(images);
        ArgumentNullException.ThrowIfNull(tokens);
        _seeds = seeds;
        _printings = printings;
        _images = images;
        _tokens = tokens;
    }

    /// \brief Gets the loading of the card pictures of the game being played.
    public Task ImagesLoaded { get; private set; } = Task.CompletedTask;

    /// \brief Raised when the user leaves the table for the deck page.
    public event EventHandler? BackRequested;

    /// \brief Gets the game being played.
    public PlaytestState State { get; private set; } = PlaytestState.New([], [], 0);

    /// \brief Gets the hand (during the mulligan, the cards chosen for the bottom are marked).
    public IReadOnlyList<PlaytestCardView> Hand => Views(State.Hand);

    /// \brief Gets how many cards the hand holds.
    public int HandCount => State.Hand.Count;

    /// \brief Gets the battlefield.
    public IReadOnlyList<PlaytestCardView> Battlefield => Views(State.Battlefield);

    /// \brief Gets the width of the battlefield table (one table unit is drawn as one pixel).
    public double TableWidth => PlaytestTable.Width;

    /// \brief Gets the height of the battlefield table.
    public double TableHeight => PlaytestTable.Height;

    /// \brief Gets how the battlefield table is zoomed (Ctrl+wheel); the whole table by default.
    [ObservableProperty]
    private PlaytestZoom _zoom = PlaytestZoom.Fit;

    /// \brief Zooms the battlefield in or out around the point under the mouse (Ctrl+wheel).
    /// \param x The point, from the left edge of the table (table units).
    /// \param y The point, from the top edge of the table.
    /// \param wheelDelta The mouse wheel delta (120 per notch; positive zooms in).
    public void ZoomAt(double x, double y, double wheelDelta) => Zoom = Zoom.ZoomAt(x, y, wheelDelta);

    /// \brief Moves the zoomed battlefield (a drag with the right button held).
    /// \param dx How far the table moves right (table units).
    /// \param dy How far the table moves down.
    public void PanBy(double dx, double dy) => Zoom = Zoom.PanBy(dx, dy);

    /// \brief Gets the graveyard, top card first.
    public IReadOnlyList<PlaytestCardView> Graveyard => Views(State.Graveyard);

    /// \brief Gets exile, top card first.
    public IReadOnlyList<PlaytestCardView> Exile => Views(State.Exile);

    /// \brief Gets the top card of the graveyard (its pile shows it), or null when it is empty.
    public PlaytestCardView? GraveyardTop => Graveyard.FirstOrDefault();

    /// \brief Gets the top card of exile (its pile shows it), or null when it is empty.
    public PlaytestCardView? ExileTop => Exile.FirstOrDefault();

    /// \brief Gets the command zone.
    public IReadOnlyList<PlaytestCardView> Command => Views(State.Command);

    /// \brief Gets how many cards the library has (its cards stay hidden: the table shows the card back and this count).
    public int LibraryCount => State.Library.Count;

    /// \brief Gets the action history, newest first (log panel).
    public IReadOnlyList<string> Log => State.Log.Reverse().ToArray();

    /// \brief Gets the life total.
    public int Life => State.Life;

    /// \brief Gets the turn number.
    public int Turn => State.Turn;

    /// \brief Gets whether the opening hand is being chosen (mulligan screen).
    public bool IsChoosingHand => State.Phase == PlaytestPhase.Mulligan;

    /// \brief Gets the line above the opening hand: the mulligans taken and how many cards to put on the bottom.
    public string OpeningHandText =>
        "Opening hand"
        + (State.Mulligans == 0 ? string.Empty : $" · mulligans: {State.Mulligans}{(State.CardsToBottom < State.Mulligans ? " (the first is free)" : string.Empty)}")
        + (State.CardsToBottom == 0 ? string.Empty : $" · click {State.CardsToBottom} card{(State.CardsToBottom == 1 ? string.Empty : "s")} to put on the bottom");

    /// \brief Starts a game of a deck: a new seed, then the opening hand.
    /// \param deck The deck to playtest.
    public void Start(Deck deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        NewGame(PlaytestState.FromDeck(deck, _seeds.NextSeed()).StartGame());
        _startedGames++;
        SelectedDeckToken = null;
        DeckTokens = [];
        OnPropertyChanged(nameof(DeckTokens));
        ImagesLoaded = LoadImagesAsync(deck);
        TokensLoaded = LoadTokensAsync(deck, _startedGames);
    }

    /// \brief Counts the tables opened, so a late load of an earlier table is ignored.
    private int _startedGames;

    /// \brief Gets the loading of the tokens the deck can make.
    public Task TokensLoaded { get; private set; } = Task.CompletedTask;

    /// \brief Gets the tokens the deck's cards can make (from the card catalog), sorted by name.
    public IReadOnlyList<DeckToken> DeckTokens { get; private set; } = [];

    /// \brief Asks the catalog which tokens the deck's cards (Commanders included) can make; an unreadable catalog
    /// offers none.
    private async Task LoadTokensAsync(Deck deck, int game)
    {
        IReadOnlyList<DeckToken> tokens;
        try
        {
            tokens = await _tokens.FindTokensAsync(deck.Entries.Select(entry => entry.OracleId).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
        }
        catch (Exception)
        {
            tokens = [];
        }

        if (game == _startedGames)
        {
            DeckTokens = tokens;
            OnPropertyChanged(nameof(DeckTokens));
        }
    }

    /// \brief Finds the cached picture of every printing of the deck (both faces of a double-faced card), then shows them.
    private async Task LoadImagesAsync(Deck deck)
    {
        var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var backPaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in deck.Entries.DistinctBy(entry => entry.SelectedPrintingScryfallId))
        {
            if (!Guid.TryParse(entry.OracleId, out var oracleId))
            {
                continue;
            }

            var printing = (await _printings.GetPrintingsForCardAsync(oracleId)).FirstOrDefault(candidate => candidate.IsSelectedPrintingOf(entry));
            if (!PrintingImages.TryGetImageUri(printing, out var imageUri))
            {
                continue;
            }

            try
            {
                paths[entry.SelectedPrintingScryfallId] = await _images.GetImagePathAsync(printing!.ScryfallId, imageUri);
                if (Uri.TryCreate(printing.BackImageUriNormal, UriKind.Absolute, out var backUri))
                {
                    backPaths[entry.SelectedPrintingScryfallId] = await _images.GetBackImagePathAsync(printing.ScryfallId, backUri);
                }
            }
            catch (Exception exception) when (PrintingImages.IsMissingPicture(exception))
            {
                // A card without a picture shows its name only (and a missing back cannot be turned to).
            }
        }

        _imagePaths = paths;
        _backImagePaths = backPaths;
        OnPropertyChanged(string.Empty);
    }

    [RelayCommand]
    private void Back() => BackRequested?.Invoke(this, EventArgs.Empty);

    /// \brief Takes a mulligan (the choice of bottom cards starts over).
    [RelayCommand]
    private void Mulligan() => Show(State.Mulligan());

    /// \brief A click on a card: during the mulligan or a scry it marks the card for the bottom, on the battlefield it
    /// taps or untaps; anywhere else it does nothing.
    [RelayCommand]
    private void Click(PlaytestCardView? card)
    {
        if (IsChoosingHand || IsScrying)
        {
            ToggleBottom(card);
        }
        else if (card is not null && IsOnBattlefield(card.Card.InstanceId))
        {
            Tap(card);
        }
    }

    /// \brief Marks or unmarks a card to go to the bottom: a hand card during the mulligan, a seen card during a scry
    /// (other cards are ignored).
    [RelayCommand]
    private void ToggleBottom(PlaytestCardView? card)
    {
        if (card is null || !CanGoToTheBottom(card.Card.InstanceId))
        {
            return;
        }

        if (!_markedForBottom.Add(card.Card.InstanceId))
        {
            _markedForBottom.Remove(card.Card.InstanceId);
        }

        OnPropertyChanged(nameof(Hand));
        OnPropertyChanged(nameof(Viewer));
        KeepCommand.NotifyCanExecuteChanged();
    }

    private bool IsOnBattlefield(int instanceId) => State.Battlefield.Exists(card => card.InstanceId == instanceId);

    private bool CanGoToTheBottom(int instanceId) =>
        (IsChoosingHand && State.CardsToBottom > 0 && State.Hand.Exists(card => card.InstanceId == instanceId))
        || (IsScrying && State.Peek(_viewerCount).Any(card => card.InstanceId == instanceId));

    private bool CanKeep() => IsChoosingHand && _markedForBottom.Count == State.CardsToBottom;

    /// \brief Keeps the opening hand, the marked cards going to the bottom.
    [RelayCommand(CanExecute = nameof(CanKeep))]
    private void Keep() => Show(State.KeepHand(_markedForBottom.ToArray()));

    /// \brief Draws a card (shortcut D).
    [RelayCommand]
    private void Draw() => Show(State.Draw());

    /// \brief Starts the next turn: untap, draw (shortcut N).
    [RelayCommand]
    private void NextTurn() => Show(State.NextTurn());

    /// \brief Gains 1 life.
    [RelayCommand]
    private void GainLife() => Show(State.ChangeLife(1));

    /// \brief Loses 1 life.
    [RelayCommand]
    private void LoseLife() => Show(State.ChangeLife(-1));

    /// \brief Undoes the last action (shortcut Ctrl+Z).
    [RelayCommand]
    private void Undo() => Show(State.Undo());

    /// \brief Restarts: the same deck, a new seed, a new opening hand.
    [RelayCommand]
    private void Restart() => NewGame(State.Restart(_seeds.NextSeed()).StartGame());

    /// \brief Puts every permanent back in slot order.
    [RelayCommand]
    private void TidyUp() => Show(State.TidyUpBattlefield());

    /// \brief Untaps every permanent (shortcut U).
    [RelayCommand]
    private void UntapAll() => Show(State.UntapAll());

    /// \brief Shuffles the library (shortcut S).
    [RelayCommand]
    private void Shuffle() => Show(State.ShuffleLibrary());

    /// \brief Taps a card, or untaps it when it is tapped (click on a battlefield card); a selected card taps or
    /// untaps the whole selection.
    [RelayCommand]
    private void Tap(PlaytestCardView? card)
    {
        if (card is not null)
        {
            var tap = !card.IsTapped;
            Act(card, (state, id) => state.CardOf(id).Tapped == tap ? state : tap ? state.Tap(id) : state.Untap(id));
        }
    }

    /// \brief Puts a card onto the battlefield.
    [RelayCommand]
    private void ToBattlefield(PlaytestCardView? card) => Act(card, (state, id) => state.MoveCard(id, PlaytestZone.Battlefield));

    /// \brief Puts a card into the hand.
    [RelayCommand]
    private void ToHand(PlaytestCardView? card) => Act(card, (state, id) => state.MoveCard(id, PlaytestZone.Hand));

    /// \brief Puts a card into the graveyard.
    [RelayCommand]
    private void ToGraveyard(PlaytestCardView? card) => Act(card, (state, id) => state.MoveCard(id, PlaytestZone.Graveyard));

    /// \brief Exiles a card.
    [RelayCommand]
    private void ToExile(PlaytestCardView? card) => Act(card, (state, id) => state.MoveCard(id, PlaytestZone.Exile));

    /// \brief Puts a card on top of the library.
    [RelayCommand]
    private void ToLibraryTop(PlaytestCardView? card) => Act(card, (state, id) => state.MoveCard(id, PlaytestZone.Library, PlaytestPosition.Top));

    /// \brief Puts a card at the bottom of the library.
    [RelayCommand]
    private void ToLibraryBottom(PlaytestCardView? card) => Act(card, (state, id) => state.MoveCard(id, PlaytestZone.Library, PlaytestPosition.Bottom));

    /// \brief Returns a card to the command zone.
    [RelayCommand]
    private void ToCommandZone(PlaytestCardView? card) => Act(card, (state, id) => state.MoveCard(id, PlaytestZone.Command));

    /// \brief Moves a card dropped on a zone (drag and drop between zones).
    /// \param instanceId The dragged card.
    /// \param zone The zone it was dropped on.
    public void Drop(int instanceId, PlaytestZone zone) => Act(instanceId, (state, id) => state.MoveCard(id, zone));

    /// \brief Puts a card dropped on the battlefield table where it was dropped (a battlefield card dragged there moves);
    /// a selected card moves the whole selection by the same amount, keeping the distances between the cards.
    /// \param instanceId The dragged card.
    /// \param x The drop point's distance from the left edge of the table (top-left corner of the card).
    /// \param y The drop point's distance from the top edge of the table.
    public void DropOnBattlefield(int instanceId, double x, double y)
    {
        var to = new PlaytestPoint(x, y);
        if (State.CardOf(instanceId).Position is not { } from)
        {
            Show(State.PlaceOnBattlefield(instanceId, to));
            return;
        }

        Act(instanceId, (state, id) => state.PlaceOnBattlefield(id, Shifted(state.CardOf(id).Position ?? from, to.X - from.X, to.Y - from.Y)));
    }

    private static PlaytestPoint Shifted(PlaytestPoint point, double dx, double dy) => new(point.X + dx, point.Y + dy);

    /// \brief Gets the picture of the card under the mouse (enlarged preview), or null.
    [ObservableProperty]
    private string? _hoveredImagePath;

    /// \brief Shows a hovered card enlarged.
    [RelayCommand]
    private void Hover(PlaytestCardView? card) => HoveredImagePath = card?.ImagePath;

    /// \brief Gets the command of a keyboard shortcut: D draw, N next turn, U untap all, S shuffle, Ctrl+Z undo.
    /// \param key The key pressed.
    /// \param modifiers The modifier keys held.
    /// \return The command, or null when the key is no shortcut.
    public ICommand? CommandForKey(Key key, ModifierKeys modifiers) => (key, modifiers) switch
    {
        (Key.D, ModifierKeys.None) => DrawCommand,
        (Key.N, ModifierKeys.None) => NextTurnCommand,
        (Key.U, ModifierKeys.None) => UntapAllCommand,
        (Key.S, ModifierKeys.None) => ShuffleCommand,
        (Key.Z, ModifierKeys.Control) => UndoCommand,
        _ => null,
    };

    /// \brief Adds one counter of a badge's type to its card (left click on the badge).
    [RelayCommand]
    private void IncreaseCounter(PlaytestCounterView? counter)
    {
        if (counter is not null)
        {
            Show(State.AddCounter(counter.InstanceId, counter.Type, 1));
        }
    }

    /// \brief Adds one plain counter (the card menu's "Add counter"): on the card, or on every selected card.
    [RelayCommand]
    private void AddCounter(PlaytestCardView? card) =>
        Act(card, (state, id) => state.AddCounter(id, PlaytestCounterView.Plain, 1));

    /// \brief Adds one +1/+1 counter (the card menu's "Add +1/+1 counter"): on the card, or on every selected card.
    [RelayCommand]
    private void AddPlusOneCounter(PlaytestCardView? card) =>
        Act(card, (state, id) => state.AddCounter(id, PlaytestCounterView.PlusOne, 1));

    /// \brief Removes one counter of a badge's type from its card (right click on the badge); the last one takes the
    /// badge away.
    [RelayCommand]
    private void DecreaseCounter(PlaytestCounterView? counter)
    {
        if (counter is not null)
        {
            Show(State.AddCounter(counter.InstanceId, counter.Type, -1));
        }
    }

    /// \brief Transforms a double-faced card (its back picture shows), or turns it back: on the card, or on every selected
    ///        card (single-faced ones stay as they are).
    [RelayCommand]
    private void Transform(PlaytestCardView? card) =>
        Act(card, (state, id) => _backImagePaths.ContainsKey(state.CardOf(id).Card.PrintingId) ? state.Transform(id) : state);

    /// \brief Turns a card face down, or back face up.
    [RelayCommand]
    private void ToggleFaceDown(PlaytestCardView? card) => Act(card, (state, id) => state.CardOf(id).FaceDown != card!.FaceDown ? state : state.ToggleFaceDown(id));

    /// \brief Applies an action to a card, when there is one.
    private void Act(PlaytestCardView? card, Func<PlaytestState, int, PlaytestState> action)
    {
        if (card is not null)
        {
            Act(card.Card.InstanceId, action);
        }
    }

    /// \brief Does an action on a card, or on the whole selection when the card is selected (one step of the game).
    private void Act(int id, Func<PlaytestState, int, PlaytestState> action) =>
        Show(_selected.Contains(id) && _selected.Count > 1 ? State.Together(Selection(), action) : action(State, id));

    /// \brief Gets the selected cards, in the order of the battlefield.
    private int[] Selection() => State.Battlefield.Select(card => card.InstanceId).Where(_selected.Contains).ToArray();

    /// \brief Selects the battlefield cards a rectangle touches (drawn by dragging on an empty part of the table).
    /// \param x1 One corner of the rectangle, from the left edge of the table.
    /// \param y1 That corner, from the top edge.
    /// \param x2 The opposite corner, from the left edge.
    /// \param y2 The opposite corner, from the top edge.
    public void SelectArea(double x1, double y1, double x2, double y2)
    {
        _selected.Clear();
        _selected.UnionWith(State.Battlefield
            .Where(card => card.Position is { } at && PlaytestTable.Touches(at, card.Tapped, new PlaytestPoint(x1, y1), new PlaytestPoint(x2, y2)))
            .Select(card => card.InstanceId));
        OnPropertyChanged(nameof(Battlefield));
    }

    /// \brief Clears the selection (a click on an empty part of the table).
    public void ClearSelection()
    {
        _selected.Clear();
        OnPropertyChanged(nameof(Battlefield));
    }

    /// \brief Shows a new game: the viewer closes and the statistics of the previous one are forgotten.
    private void NewGame(PlaytestState state)
    {
        _viewerMode = ViewerMode.Closed;
        Show(state);
        ResetStatistics();
    }

    /// \brief Shows a new state of the game: every zone and counter of the table is read again.
    private void Show(PlaytestState state)
    {
        _markedForBottom.Clear();
        State = state;
        IsLibraryPanelOpen = false;
        _selected.IntersectWith(state.Battlefield.Select(card => card.InstanceId));
        OnPropertyChanged(string.Empty);
        KeepCommand.NotifyCanExecuteChanged();
    }

    private IReadOnlyList<PlaytestCardView> Views(IEnumerable<PlaytestCard> cards) =>
        cards.Select(card => new PlaytestCardView(card, ImageOf(card), _markedForBottom.Contains(card.InstanceId), _selected.Contains(card.InstanceId))
        {
            CanTransform = _backImagePaths.ContainsKey(card.Card.PrintingId),
        }).ToArray();

    /// \brief Gets the picture of the face a card shows: its back when it is transformed.
    private string? ImageOf(PlaytestCard card) =>
        (card.Transformed ? _backImagePaths.GetValueOrDefault(card.Card.PrintingId) : null)
        ?? _imagePaths.GetValueOrDefault(card.Card.PrintingId)
        ?? _tokenImagePaths.GetValueOrDefault(card.Card.PrintingId);
}
