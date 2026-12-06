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

    /// <summary>
    /// Gets the current grouped deck content.
    /// </summary>
    public ObservableCollection<DeckViewGroup> Groups { get; } = [];

    /// <summary>
    /// Gets the number of copies in the list (quantities summed).
    /// </summary>
    public int CardCount => ZoneEntries().Sum(entry => entry.Quantity);

    /// <summary>
    /// Gets the tab title, e.g. "Mainboard (60)".
    /// </summary>
    public string Title => $"{Zone?.ToString() ?? "Deck"} ({CardCount})";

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

    private IEnumerable<DeckCardEntry> ZoneEntries() =>
        _deck.Entries.Where(entry => Zone is null || entry.Zone == Zone);

    private IEnumerable<DeckViewGroup> BuildGroups()
    {
        var visible = ZoneEntries().ToHashSet();
        if (!string.IsNullOrWhiteSpace(TagFilter))
        {
            visible.IntersectWith(_projection.FilterByTag(_deck, TagFilter));
        }

        return _projection.GetGroups(_deck, TagsEnabled)
            .Select(group => group with { Entries = group.Entries.Where(visible.Contains).ToArray() })
            .Where(group => group.Entries.Count > 0);
    }

    /// <summary>
    /// Gets or sets whether tagged grouping is active.
    /// </summary>
    [ObservableProperty]
    private bool _tagsEnabled;

    /// <summary>
    /// Gets or sets the normalized tag used to filter visible entries.
    /// </summary>
    [ObservableProperty]
    private string? _tagFilter;

    partial void OnTagsEnabledChanged(bool value) => Refresh();

    partial void OnTagFilterChanged(string? value) => Refresh();
}
