using System.Collections.ObjectModel;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief One Commander slot of the new-deck dialog: suggests Commanders as the user types and reports the chosen card.
public sealed partial class CommanderSlotViewModel : ObservableObject
{
    private static readonly ColorIdentity AnyIdentity = ColorIdentity.Parse("W,U,B,R,G");

    private readonly Action<CardSearchResult> _onSelected;
    private readonly Func<CardSearchResult, bool> _accepts;
    private readonly DebouncedSearch _debounce;

    /// \brief Creates a Commander slot.
    /// \param search The card search service.
    /// \param onSelected Called with the Commander the user picks.
    /// \param time The clock driving the typing pause (same delay as the card search).
    /// \param accepts Optional filter on the Commanders this slot offers (e.g. only valid partners).
    public CommanderSlotViewModel(
        ICardSearchService search,
        Action<CardSearchResult> onSelected,
        TimeProvider time,
        Func<CardSearchResult, bool>? accepts = null)
    {
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(onSelected);
        ArgumentNullException.ThrowIfNull(time);
        _onSelected = onSelected;
        _accepts = accepts ?? (_ => true);
        _debounce = new DebouncedSearch(
            time,
            query => search.SearchCardsAsync(query, AnyIdentity, enforceColorIdentity: false, onlyCommanders: true),
            Show);
    }

    /// \brief Gets or sets the text typed in the slot's search box.
    [ObservableProperty]
    private string _query = string.Empty;

    /// \brief Gets the Commanders matching the last search.
    public ObservableCollection<CardSearchResult> Results { get; } = [];

    /// \brief Gets the search started by the last change of the query (completed when idle).
    public Task CurrentSearch => _debounce.Current;

    partial void OnQueryChanged(string value) => _debounce.Submit(value);

    private void Show(IReadOnlyList<CardSearchResult> results)
    {
        Results.Clear();
        foreach (var result in results.Where(_accepts))
        {
            Results.Add(result);
        }
    }

    /// \brief Empties the search box and the results.
    public void Clear()
    {
        Query = string.Empty;
        Results.Clear();
    }

    [RelayCommand]
    private void Select(CardSearchResult? commander)
    {
        if (commander is null)
        {
            return;
        }

        // The box now shows the picked Commander: that is not a search.
        Query = commander.Name;
        _debounce.Invalidate();
        Results.Clear();
        _onSelected(commander);
    }
}
