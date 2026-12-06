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
    private Deck? _shownDeck;

    /// \brief Creates the zone tabs over the open-deck session.
    /// \param session The open-deck session.
    /// \param dialogs Opens the printing selector modal.
    /// \param createPrintingSelector Creates a fresh printing selector for each opening.
    public DeckZonesViewModel(
        DeckSession session,
        IDialogService dialogs,
        Func<PrintingSelectorViewModel> createPrintingSelector)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(createPrintingSelector);
        _session = session;
        _dialogs = dialogs;
        _createPrintingSelector = createPrintingSelector;
        _session.Changed += (_, _) => Refresh();
        Refresh();
    }

    /// \brief Gets the cards not in the last commit (their rows are green).
    [ObservableProperty]
    private IReadOnlySet<string> _newCardIds = new HashSet<string>();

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
    private DeckListViewModel? _selectedTab;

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
