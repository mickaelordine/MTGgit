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

    /// \brief Gets the zone tabs (Mainboard, Sideboard, Considering); empty while no deck is open.
    public ObservableCollection<DeckListViewModel> Tabs { get; } = [];

    /// \brief Gets or sets whether every tab groups its cards by tag instead of by card type.
    [ObservableProperty]
    private bool _tagsEnabled;

    /// \brief Gets or sets the tag every tab is filtered by (empty: no filter).
    [ObservableProperty]
    private string? _tagFilter;

    partial void OnTagsEnabledChanged(bool value)
    {
        foreach (var tab in Tabs)
        {
            tab.TagsEnabled = value;
        }
    }

    partial void OnTagFilterChanged(string? value)
    {
        foreach (var tab in Tabs)
        {
            tab.TagFilter = value;
        }
    }

    private void Refresh()
    {
        if (!ReferenceEquals(_shownDeck, _session.Deck))
        {
            _shownDeck = _session.Deck;
            Tabs.Clear();
            if (_shownDeck is not null)
            {
                foreach (var zone in TabZones)
                {
                    Tabs.Add(new DeckListViewModel(_shownDeck, zone) { TagsEnabled = TagsEnabled, TagFilter = TagFilter });
                }
            }

            return;
        }

        foreach (var tab in Tabs)
        {
            tab.Refresh();
        }
    }

    [RelayCommand]
    private void Increment(DeckCardEntry? entry) => Edit(entry, (deck, printing) => deck.IncrementCard(printing));

    [RelayCommand]
    private void Decrement(DeckCardEntry? entry) => Edit(entry, (deck, printing) => deck.DecrementCard(printing));

    [RelayCommand]
    private void Remove(DeckCardEntry? entry) => Edit(entry, (deck, printing) => deck.RemoveCard(printing));

    [RelayCommand]
    private void MoveToMainboard(DeckCardEntry? entry) => Move(entry, DeckZone.Mainboard);

    [RelayCommand]
    private void MoveToSideboard(DeckCardEntry? entry) => Move(entry, DeckZone.Sideboard);

    [RelayCommand]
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
            _session.Edit(deck => deck.ChangePrinting(current, chosen));
        }
    }

    private void Move(DeckCardEntry? entry, DeckZone zone) =>
        Edit(entry, (deck, printing) => deck.MoveCard(printing, zone));

    private void Edit(DeckCardEntry? entry, Action<Deck, string> change)
    {
        if (entry is not null)
        {
            _session.Edit(deck => change(deck, entry.SelectedPrintingScryfallId));
        }
    }
}
