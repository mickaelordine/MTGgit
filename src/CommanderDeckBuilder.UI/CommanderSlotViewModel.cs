using System.Collections.ObjectModel;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief One Commander slot of the new-deck dialog: searches the Commander catalog and reports the chosen card.
public sealed partial class CommanderSlotViewModel : ObservableObject
{
    private static readonly ColorIdentity AnyIdentity = ColorIdentity.Parse("W,U,B,R,G");

    private readonly ICardSearchService _search;
    private readonly Action<CardSearchResult> _onSelected;
    private readonly Func<CardSearchResult, bool> _accepts;

    /// \brief Creates a Commander slot.
    /// \param search The card search service.
    /// \param onSelected Called with the Commander the user picks.
    /// \param accepts Optional filter on the Commanders this slot offers (e.g. only valid partners).
    public CommanderSlotViewModel(
        ICardSearchService search,
        Action<CardSearchResult> onSelected,
        Func<CardSearchResult, bool>? accepts = null)
    {
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(onSelected);
        _search = search;
        _onSelected = onSelected;
        _accepts = accepts ?? (_ => true);
    }

    /// \brief Gets or sets the text typed in the slot's search box.
    [ObservableProperty]
    private string _query = string.Empty;

    /// \brief Gets the Commanders matching the last search.
    public ObservableCollection<CardSearchResult> Results { get; } = [];

    [RelayCommand]
    private async Task SearchAsync()
    {
        if (string.IsNullOrWhiteSpace(Query))
        {
            Results.Clear();
            return;
        }

        var results = await _search.SearchCardsAsync(
            Query,
            AnyIdentity,
            enforceColorIdentity: false,
            onlyCommanders: true);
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

        Results.Clear();
        Query = commander.Name;
        _onSelected(commander);
    }
}
