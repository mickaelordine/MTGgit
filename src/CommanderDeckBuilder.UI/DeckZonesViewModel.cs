using System.Collections.ObjectModel;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The center of the editor: one tab per deck zone and the actions on a card entry.
public sealed partial class DeckZonesViewModel : ObservableObject
{
    private static readonly DeckZone[] TabZones = [DeckZone.Mainboard, DeckZone.Sideboard, DeckZone.Considering];

    private readonly DeckSession _session;
    private readonly IDialogService _dialogs;
    private readonly Func<PrintingSelectorViewModel> _createPrintingSelector;
    private readonly TagColorBook _tagColorBook;
    private readonly IClipboard _clipboard;
    private Deck? _shownDeck;

    /// \brief Creates the zone tabs over the open-deck session.
    /// \param session The open-deck session.
    /// \param dialogs Opens the printing selector modal.
    /// \param createPrintingSelector Creates a fresh printing selector for each opening.
    /// \param tagColors Gives every tag its lasting color.
    /// \param clipboard Receives a copied card name.
    public DeckZonesViewModel(
        DeckSession session,
        IDialogService dialogs,
        Func<PrintingSelectorViewModel> createPrintingSelector,
        TagColorBook tagColors,
        IClipboard clipboard)
    {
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

    /// \brief Gets the cards not in the last commit (their rows are green).
    [ObservableProperty]
    private IReadOnlySet<string> _newCardIds = new HashSet<string>();

    /// \brief Gets the color of every tag of the open deck (tag to "#RRGGBB").
    [ObservableProperty]
    private IReadOnlyDictionary<string, string> _tagColors = new Dictionary<string, string>();

    /// \brief Gets the latest update of TagColors (it reads and writes the tag color store).
    public Task TagColorsUpdate { get; private set; } = Task.CompletedTask;

    /// \brief Gets the zone tabs (Mainboard, Sideboard, Considering); empty while no deck is open.
    public ObservableCollection<DeckListViewModel> Tabs { get; } = [];

    /// \brief Gets or sets whether every tab groups its cards by tag instead of by card type.
    [ObservableProperty]
    private bool _tagsEnabled;

    /// \brief Gets why the last action was refused (e.g. an invalid number of copies), or null.
    [ObservableProperty]
    private string? _errorMessage;

    /// \brief Gets or sets the tab being shown; opening a deck selects the Mainboard.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanGroupByTag))]
    private DeckListViewModel? _selectedTab;

    /// \brief Gets whether the tab being shown can group its cards by tag (the Sideboard never does).
    public bool CanGroupByTag => SelectedTab?.CanGroupByTag ?? false;

    partial void OnTagsEnabledChanged(bool value)
    {
        foreach (var tab in Tabs)
        {
            tab.TagsEnabled = value;
        }
    }

    private void Refresh()
    {
        NewCardIds = _session.Deck is { } deck && _session.Head is { } head
            ? head.Snapshot.NewCardsIn(deck)
            : new HashSet<string>();
        TagColorsUpdate = RefreshTagColorsAsync(_session.Deck?.Entries.SelectMany(entry => entry.Tags).ToArray() ?? []);
        if (!ReferenceEquals(_shownDeck, _session.Deck))
        {
            _shownDeck = _session.Deck;
            Tabs.Clear();
            if (_shownDeck is not null)
            {
                foreach (var zone in TabZones)
                {
                    Tabs.Add(new DeckListViewModel(_shownDeck, zone) { TagsEnabled = TagsEnabled });
                }
            }

            SelectedTab = Tabs.FirstOrDefault(tab => tab.Zone == DeckZone.Mainboard);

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

    [RelayCommand(CanExecute = nameof(IsInThe99))]
    private void MoveToMainboard(DeckCardEntry? entry) => Move(entry, DeckZone.Mainboard);

    [RelayCommand(CanExecute = nameof(IsInThe99))]
    private void MoveToSideboard(DeckCardEntry? entry) => Move(entry, DeckZone.Sideboard);

    [RelayCommand(CanExecute = nameof(IsInThe99))]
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

    [RelayCommand]
    private async Task ChangePrintingAsync(DeckCardEntry? entry)
    {
        if (entry is null)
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
