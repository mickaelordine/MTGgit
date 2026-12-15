using System.Collections.ObjectModel;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief One order offered above the deck.
/// \param Order The order.
/// \param Label Its name on screen.
public sealed record DeckCardOrderOption(DeckCardOrder Order, string Label);

/// \brief The center of the editor: one tab per deck zone and the actions on a card entry.
public sealed partial class DeckZonesViewModel : ObservableObject
{
    private static readonly DeckZone[] TabZones = [DeckZone.Mainboard, DeckZone.Sideboard, DeckZone.Considering];

    private readonly DeckSession _session;
    private readonly IDialogService _dialogs;
    private readonly Func<PrintingSelectorViewModel> _createPrintingSelector;
    private readonly TagColorBook _tagColorBook;
    private readonly IClipboard _clipboard;
    private readonly IPrintingService _printings;
    private Deck? _shownDeck;
    private IReadOnlyDictionary<Guid, CardPrice> _prices = new Dictionary<Guid, CardPrice>();
    private long _sortVersion;

    /// \brief Creates the zone tabs over the open-deck session.
    /// \param session The open-deck session.
    /// \param dialogs Opens the printing selector modal.
    /// \param createPrintingSelector Creates a fresh printing selector for each opening.
    /// \param tagColors Gives every tag its lasting color.
    /// \param clipboard Receives a copied card name.
    /// \param printings Gives the prices of the printings (price order).
    public DeckZonesViewModel(
        DeckSession session,
        IDialogService dialogs,
        Func<PrintingSelectorViewModel> createPrintingSelector,
        TagColorBook tagColors,
        IClipboard clipboard,
        IPrintingService printings)
    {
        ArgumentNullException.ThrowIfNull(printings);
        _printings = printings;
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(createPrintingSelector);
        ArgumentNullException.ThrowIfNull(tagColors);
        ArgumentNullException.ThrowIfNull(clipboard);
        _clipboard = clipboard;
        _session = session;
        _dialogs = dialogs;
        _createPrintingSelector = createPrintingSelector;
        _tagColorBook = tagColors;
        _session.Changed += (_, _) => Refresh();
        Refresh();
    }

    /// \brief Gets the orders offered above the deck.
    public IReadOnlyList<DeckCardOrderOption> SortOptions { get; } =
    [
        new(DeckCardOrder.ManaValue, "Mana value"),
        new(DeckCardOrder.Name, "Name"),
        new(DeckCardOrder.Price, "Price"),
    ];

    /// \brief Gets or sets what the cards of every group are ordered by (mana value by default).
    [ObservableProperty]
    private DeckCardOrder _sortOrder = DeckCardOrder.ManaValue;

    /// \brief Gets or sets whether the highest (or last in the alphabet) cards come first.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortDirectionSymbol))]
    private bool _sortDescending;

    /// \brief Gets the symbol of the direction button: ↑ ascending, ↓ descending.
    public string SortDirectionSymbol => SortDescending ? "↓" : "↑";

    /// \brief Gets the latest reordering of the tabs (the price order reads the printing prices first).
    public Task SortUpdate { get; private set; } = Task.CompletedTask;

    partial void OnSortOrderChanged(DeckCardOrder value) => SortUpdate = ApplySortAsync();

    partial void OnSortDescendingChanged(bool value) => SortUpdate = ApplySortAsync();

    [RelayCommand]
    private void ToggleSortDirection() => SortDescending = !SortDescending;

    /// \brief Orders every tab; the price order first fetches the prices of the deck's printings.
    private async Task ApplySortAsync()
    {
        var version = ++_sortVersion;
        if (SortOrder == DeckCardOrder.Price && _shownDeck is { } deck)
        {
            var ids = deck.Entries
                .Select(entry => Guid.TryParse(entry.SelectedPrintingScryfallId, out var id) ? id : Guid.Empty)
                .Where(id => id != Guid.Empty)
                .ToArray();
            try
            {
                var prices = await _printings.GetPricesAsync(ids);
                if (version != _sortVersion)
                {
                    return;
                }

                _prices = prices;
            }
            catch (Exception exception)
            {
                if (version != _sortVersion)
                {
                    return;
                }

                // The cards are still ordered (by the prices known so far, unknown ones last).
                ErrorMessage = $"Prices could not be read: {exception.Message}";
            }
        }

        var sort = new DeckCardSort(SortOrder, SortDescending);
        foreach (var tab in Tabs)
        {
            tab.SetOrder(sort, PriceOf);
        }
    }

    /// \brief The price an entry is ordered by: its printing's euro price, else its dollar price.
    private decimal? PriceOf(DeckCardEntry entry) =>
        Guid.TryParse(entry.SelectedPrintingScryfallId, out var id) && _prices.TryGetValue(id, out var price)
            ? price.Eur ?? price.Usd
            : null;

    /// \brief Gets the entries changed since the last commit: new, moved, other copies or printing and how (the color of their rows).
    [ObservableProperty]
    private IReadOnlyDictionary<DeckCardEntry, EntryChange> _changedEntries = new Dictionary<DeckCardEntry, EntryChange>();

    /// \brief Gets the color of every tag of the open deck (tag to "#RRGGBB").
    [ObservableProperty]
    private IReadOnlyDictionary<string, string> _tagColors = new Dictionary<string, string>();

    /// \brief Gets the latest update of TagColors (it reads and writes the tag color store).
    public Task TagColorsUpdate { get; private set; } = Task.CompletedTask;

    /// \brief Gets the zone tabs (Mainboard, Sideboard, Considering); empty while no deck is open.
    public ObservableCollection<DeckListViewModel> Tabs { get; } = [];

    /// \brief Gets or sets whether the tab being shown groups its cards by tag instead of by card type; every zone keeps
    ///        its own choice (off when a deck opens).
    public bool TagsEnabled
    {
        get => SelectedTab?.TagsEnabled ?? false;
        set
        {
            if (SelectedTab is { } tab && tab.TagsEnabled != value)
            {
                tab.TagsEnabled = value;
                OnPropertyChanged();
            }
        }
    }

    /// \brief Gets why the last action was refused (e.g. an invalid number of copies), or null.
    [ObservableProperty]
    private string? _errorMessage;

    /// \brief Gets or sets the tab being shown; opening a deck selects the Mainboard.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanGroupByTag))]
    [NotifyPropertyChangedFor(nameof(TagsEnabled))]
    private DeckListViewModel? _selectedTab;

    /// \brief Gets whether a tab is shown whose cards can be grouped by tag (every zone can).
    public bool CanGroupByTag => SelectedTab is not null;

    private void Refresh()
    {
        ChangedEntries = _session.Deck is { } deck && _session.Head is { } head
            ? head.Snapshot.ChangedEntriesIn(deck)
            : new Dictionary<DeckCardEntry, EntryChange>();
        TagColorsUpdate = RefreshTagColorsAsync(_session.Deck?.Entries.SelectMany(entry => entry.Tags).ToArray() ?? []);
        if (!ReferenceEquals(_shownDeck, _session.Deck))
        {
            _shownDeck = _session.Deck;
            Tabs.Clear();
            if (_shownDeck is not null)
            {
                foreach (var zone in TabZones)
                {
                    Tabs.Add(new DeckListViewModel(_shownDeck, zone));
                }
            }

            SelectedTab = Tabs.FirstOrDefault(tab => tab.Zone == DeckZone.Mainboard);
            SortUpdate = ApplySortAsync();
            return;
        }

        if (SortOrder == DeckCardOrder.Price)
        {
            // A new card or printing may have a price not fetched yet.
            SortUpdate = ApplySortAsync();
            return;
        }

        foreach (var tab in Tabs)
        {
            tab.Refresh();
        }
    }

    private async Task RefreshTagColorsAsync(IReadOnlyList<string> tags)
    {
        try
        {
            TagColors = await _tagColorBook.ColorsForAsync(tags);
        }
        catch (Exception exception)
        {
            ErrorMessage = $"Tag colors could not be saved: {exception.Message}";
        }
    }

    /// \brief Whether a card dragged onto a group would get the group's tag: tag grouping on, a tag group, a card without it.
    /// \param entry The dragged card.
    /// \param group The group under the mouse.
    /// \return True when dropping tags the card.
    public bool CanTagByDrop(DeckCardEntry? entry, DeckViewGroup? group) =>
        TagsEnabled && entry is not null && group?.Tag is { } tag && !entry.Tags.Contains(tag, StringComparer.Ordinal);

    /// \brief Gives the dragged card the tag of the group it was dropped on (nothing when CanTagByDrop is false).
    /// \param entry The dragged card.
    /// \param group The group it was dropped on.
    public void TagByDrop(DeckCardEntry? entry, DeckViewGroup? group)
    {
        if (CanTagByDrop(entry, group))
        {
            Edit(entry, (deck, printing, zone) => deck.AddTag(printing, group!.Tag!, zone));
        }
    }

    /// \brief The Commander card keeps its zone and its single copy (Core refuses it), so those actions are not offered.
    private static bool IsInThe99(DeckCardEntry? entry) => entry is not null && entry.Zone != DeckZone.Commander;

    [RelayCommand(CanExecute = nameof(IsInThe99))]
    private void Increment(DeckCardEntry? entry) => Edit(entry, (deck, printing, zone) => deck.IncrementCard(printing, zone));

    [RelayCommand(CanExecute = nameof(IsInThe99))]
    private void AddMore(DeckCardEntry? entry)
    {
        if (entry is null)
        {
            return;
        }

        if (CopyCountPrompt.TryAsk(_dialogs, entry.CardName, out var count, out var error))
        {
            Edit(entry, (deck, printing, zone) => deck.AddCopies(printing, count, zone));
        }

        ErrorMessage = error;
    }

    [RelayCommand(CanExecute = nameof(IsInThe99))]
    private void Decrement(DeckCardEntry? entry) => Edit(entry, (deck, printing, zone) => deck.DecrementCard(printing, zone));

    [RelayCommand(CanExecute = nameof(IsInThe99))]
    private void Remove(DeckCardEntry? entry) => Edit(entry, (deck, printing, zone) => deck.RemoveCard(printing, zone));

    /// \brief A card of the 99 moves to any zone but the one it is already in.
    private static bool CanMoveTo(DeckCardEntry? entry, DeckZone zone) => IsInThe99(entry) && entry!.Zone != zone;

    private static bool CanMoveToMainboard(DeckCardEntry? entry) => CanMoveTo(entry, DeckZone.Mainboard);

    private static bool CanMoveToSideboard(DeckCardEntry? entry) => CanMoveTo(entry, DeckZone.Sideboard);

    private static bool CanMoveToConsidering(DeckCardEntry? entry) => CanMoveTo(entry, DeckZone.Considering);

    [RelayCommand(CanExecute = nameof(CanMoveToMainboard))]
    private void MoveToMainboard(DeckCardEntry? entry) => Move(entry, DeckZone.Mainboard);

    [RelayCommand(CanExecute = nameof(CanMoveToSideboard))]
    private void MoveToSideboard(DeckCardEntry? entry) => Move(entry, DeckZone.Sideboard);

    [RelayCommand(CanExecute = nameof(CanMoveToConsidering))]
    private void MoveToConsidering(DeckCardEntry? entry) => Move(entry, DeckZone.Considering);

    /// \brief Copies the card's name; a clipboard held by another program is reported, never a crash.
    [RelayCommand]
    private void CopyName(DeckCardEntry? entry)
    {
        if (entry is null)
        {
            return;
        }

        try
        {
            _clipboard.SetText(entry.CardName);
            ErrorMessage = null;
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            ErrorMessage = "The clipboard is busy (another program is using it). Try again.";
        }
    }

    /// \brief Opens the printing selector of an entry and applies the chosen printing.
    /// \param parameter The entry; anything else (the {DisconnectedItem} of a rebuilt row) is ignored.
    [RelayCommand]
    private async Task ChangePrintingAsync(object? parameter)
    {
        if (parameter is not DeckCardEntry entry)
        {
            return;
        }

        var selector = _createPrintingSelector();
        await selector.LoadAsync(entry);
        if (!_dialogs.ShowPrintingSelector(selector) || selector.SelectedOption is null)
        {
            return;
        }

        var current = entry.SelectedPrintingScryfallId;
        var chosen = selector.SelectedOption.Printing.ScryfallId.ToString("D");
        if (chosen != current)
        {
            _session.Edit(deck => deck.ChangePrinting(current, chosen, entry.Zone));
        }
    }

    private void Move(DeckCardEntry? entry, DeckZone zone) =>
        Edit(entry, (deck, printing, from) => deck.MoveCard(printing, zone, from));

    /// \brief Applies a change to one entry, identified by its printing and its zone.
    private void Edit(DeckCardEntry? entry, Action<Deck, string, DeckZone> change)
    {
        ErrorMessage = null;
        if (entry is not null)
        {
            _session.Edit(deck => change(deck, entry.SelectedPrintingScryfallId, entry.Zone));
        }
    }
}
