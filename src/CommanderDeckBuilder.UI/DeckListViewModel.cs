using System.Collections.ObjectModel;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CommanderDeckBuilder.UI;

/// <summary>
/// Exposes observable, grouped and filterable deck-list content for the deck view,
/// optionally limited to one zone (one tab of the editor).
/// </summary>
public sealed partial class DeckListViewModel : ObservableObject
{
    private readonly Deck _deck;
    private readonly DeckViewProjection _projection = new();
    private DeckCardSort _sort = DeckCardSort.Default;
    private Func<DeckCardEntry, decimal?>? _price;

    /// <summary>
    /// Creates the deck-list view model over a deck.
    /// </summary>
    /// <param name="deck">The deck whose entries are grouped and filtered.</param>
    /// <param name="zone">The zone shown by this list, or null for every zone.</param>
    public DeckListViewModel(Deck deck, DeckZone? zone = null)
    {
        ArgumentNullException.ThrowIfNull(deck);
        _deck = deck;
        Zone = zone;
        Refresh();
    }

    /// <summary>
    /// Gets the zone shown by this list, or null when it shows the whole deck.
    /// </summary>
    public DeckZone? Zone { get; }

    /// \brief Gets whether this list can group its cards by tag (the Sideboard always groups by card type).
    public bool CanGroupByTag => Zone != DeckZone.Sideboard;

    /// <summary>
    /// Gets the current grouped deck content.
    /// </summary>
    public ObservableCollection<DeckViewGroup> Groups { get; } = [];

    /// <summary>
    /// Gets the number of copies in the list (quantities summed).
    /// </summary>
    public int CardCount => ZoneEntries().Sum(entry => entry.Quantity);

    /// \brief Gets the zone name shown on the tab, e.g. "Mainboard" (the count is shown apart, in a badge).
    public string Name => Zone?.ToString() ?? "Deck";

    /// <summary>
    /// Gets the tab title, e.g. "Mainboard (60)".
    /// </summary>
    public string Title => $"{Name} ({CardCount})";

    /// \brief Orders the cards of every group, then rebuilds the groups.
    /// \param sort The order.
    /// \param price The price of an entry's printing (price order), or null.
    public void SetOrder(DeckCardSort sort, Func<DeckCardEntry, decimal?>? price)
    {
        ArgumentNullException.ThrowIfNull(sort);
        _sort = sort;
        _price = price;
        Refresh();
    }

    /// <summary>
    /// Rebuilds the groups after the deck changed.
    /// </summary>
    public void Refresh()
    {
        Groups.Clear();
        foreach (var group in BuildGroups())
        {
            Groups.Add(group);
        }

        OnPropertyChanged(nameof(CardCount));
        OnPropertyChanged(nameof(Title));
    }

    /// \brief The entries of the tab; the Mainboard tab also lists the Commander cards (Commander + 99 = 100).
    private IEnumerable<DeckCardEntry> ZoneEntries() =>
        _deck.Entries.Where(entry => Zone is null || entry.Zone == Zone || (Zone == DeckZone.Mainboard && entry.Zone == DeckZone.Commander));

    private IEnumerable<DeckViewGroup> BuildGroups()
    {
        var visible = ZoneEntries().ToHashSet();
        return _projection.GetGroups(_deck, TagsEnabled && CanGroupByTag, _sort, _price)
            .Select(group => group with { Entries = group.Entries.Where(visible.Contains).ToArray() })
            .Where(group => group.Entries.Count > 0);
    }

    /// <summary>
    /// Gets or sets whether tagged grouping is active.
    /// </summary>
    [ObservableProperty]
    private bool _tagsEnabled;

    partial void OnTagsEnabledChanged(bool value) => Refresh();

}
