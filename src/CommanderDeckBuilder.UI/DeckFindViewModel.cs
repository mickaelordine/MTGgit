using System.Collections.Specialized;
using System.ComponentModel;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief Find in deck (Ctrl+F): the cards of the shown tab whose name holds every word typed, in the order they are
/// listed; F3 / Shift+F3 move between them (wrapping around), Escape closes the bar and removes the highlight.
public sealed partial class DeckFindViewModel : ObservableObject
{
    private DeckListViewModel? _tab;
    private DeckCardEntry? _wanted;

    /// \brief Creates the find bar over the zone tabs.
    /// \param zones The zone tabs of the builder.
    public DeckFindViewModel(DeckZonesViewModel zones)
    {
        ArgumentNullException.ThrowIfNull(zones);
        zones.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DeckZonesViewModel.SelectedTab))
            {
                Watch(zones.SelectedTab);
            }
        };
        Watch(zones.SelectedTab);
    }

    /// \brief Raised when the find box should take the keyboard focus (Ctrl+F, even when the bar is already open).
    public event EventHandler? FocusRequested;

    /// \brief Gets whether the find bar is shown.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HighlightQuery))]
    private bool _isOpen;

    /// \brief Gets or sets the words being looked for.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HighlightQuery))]
    private string _query = string.Empty;

    /// \brief Gets the match the user is on (outlined and scrolled into view), or null.
    [ObservableProperty]
    private DeckCardEntry? _currentEntry;

    /// \brief Gets where the user is ("2 of 5", "No matches"), or null before anything is typed.
    [ObservableProperty]
    private string? _statusText;

    /// \brief Gets the words the card names highlight: the query while the bar is open, else nothing.
    public string HighlightQuery => IsOpen ? Query : string.Empty;

    /// \brief Gets the matching cards of the shown tab, in the order they are listed.
    public IReadOnlyList<DeckCardEntry> Matches { get; private set; } = [];

    [RelayCommand]
    private void Open()
    {
        IsOpen = true;
        FocusRequested?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Close()
    {
        IsOpen = false;
        Query = string.Empty;
    }

    /// \brief Moves to the next match (F3, Enter); with the bar closed, opens it.
    [RelayCommand]
    private void Next() => Move(+1);

    /// \brief Moves to the previous match (Shift+F3, Shift+Enter); with the bar closed, opens it.
    [RelayCommand]
    private void Previous() => Move(-1);

    partial void OnIsOpenChanged(bool value) => Find();

    partial void OnQueryChanged(string value)
    {
        _wanted = null;
        Find();
    }

    private void Move(int step)
    {
        if (!IsOpen)
        {
            Open();
            return;
        }

        if (Matches.Count == 0)
        {
            return;
        }

        var index = CurrentEntry is null ? -1 : IndexOf(CurrentEntry);
        _wanted = Matches[((index + step) % Matches.Count + Matches.Count) % Matches.Count];
        Find();
    }

    /// \brief Follows the groups of the shown tab: they are rebuilt on every edit, order or grouping change.
    private void Watch(DeckListViewModel? tab)
    {
        if (_tab is not null)
        {
            _tab.Groups.CollectionChanged -= OnGroupsChanged;
        }

        _tab = tab;
        if (_tab is not null)
        {
            _tab.Groups.CollectionChanged += OnGroupsChanged;
        }

        Find();
    }

    private void OnGroupsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Find();

    /// \brief Finds the matches again; the wanted card stays current while it matches (groups are rebuilt one by one,
    ///        so it may be missing for a moment), else the first match is.
    private void Find()
    {
        Matches = IsOpen && _tab is not null
            ? _tab.Groups.SelectMany(group => group.Entries)
                .Where(entry => CardNameFind.Matches(entry.CardName, Query))
                .Distinct(ReferenceEqualityComparer.Instance)
                .Cast<DeckCardEntry>()
                .ToArray()
            : [];
        OnPropertyChanged(nameof(Matches));
        CurrentEntry = _wanted is not null && IndexOf(_wanted) >= 0 ? _wanted : Matches.FirstOrDefault();
        StatusText = !IsOpen || string.IsNullOrWhiteSpace(Query) ? null
            : CurrentEntry is null ? "No matches"
            : $"{IndexOf(CurrentEntry) + 1} of {Matches.Count}";
    }

    private int IndexOf(DeckCardEntry entry)
    {
        for (var index = 0; index < Matches.Count; index++)
        {
            if (ReferenceEquals(Matches[index], entry))
            {
                return index;
            }
        }

        return -1;
    }
}
