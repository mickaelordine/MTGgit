using System.Collections.ObjectModel;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief A section that suggests cards for the open deck: a list, best first, each card addable to three zones.
public abstract partial class CardSuggestionsViewModel : ObservableObject
{
    private readonly IPrintingService _printings;
    private long _searchVersion;

    /// \brief Creates the section.
    /// \param session The open-deck session.
    /// \param printings The printing catalog, used to pick the printing of an added card.
    protected CardSuggestionsViewModel(DeckSession session, IPrintingService printings)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(printings);
        Session = session;
        _printings = printings;
        Session.Changed += (_, _) => MarkAddedCards();
    }

    /// \brief Gets the section name shown in the switcher.
    public abstract string Name { get; }

    /// \brief Gets the switcher tool tip.
    public abstract string Title { get; }

    /// \brief Gets no card count: the switcher shows no badge for this section.
    public int? CardCount => null;

    /// \brief Gets whether a search is running.
    [ObservableProperty]
    private bool _isSearching;

    /// \brief Gets why nothing is shown or why a card was not added, or null.
    [ObservableProperty]
    private string? _statusMessage;

    /// \brief Gets the suggested cards, best first.
    public ObservableCollection<SimilarCardRow> Results { get; } = [];

    /// \brief Gets the open-deck session.
    protected DeckSession Session { get; }

    /// \brief Searches and shows the cards found; an older search still running is ignored.
    /// \param search Finds the cards; null when the asked card is unknown.
    /// \param unknown Said when the asked card is unknown.
    /// \param nothing Said when no card is found; null to say nothing.
    /// \return Whether the search ended well and its cards are shown.
    protected async Task<bool> SearchAsync(Func<Task<IReadOnlyList<SimilarCard>?>> search, string unknown, string? nothing)
    {
        var version = ++_searchVersion;
        IsSearching = true;
        StatusMessage = null;
        IReadOnlyList<SimilarCard>? found = null;
        string? error = null;
        try
        {
            found = await search();
        }
        catch (Exception exception)
        {
            error = $"The search failed: {exception.Message}";
        }

        if (version != _searchVersion)
        {
            return false;
        }

        IsSearching = false;
        Results.Clear();
        // A Commander without a card in the deck (no known printing) is not among the excluded entries.
        foreach (var card in (found ?? []).Where(card => Session.Deck?.IsCommanderCard(card.Card.OracleId, card.Card.Name) != true))
        {
            Results.Add(new SimilarCardRow(card));
        }

        MarkAddedCards();
        StatusMessage = error ?? (found is null ? unknown : Results.Count == 0 ? nothing : null);
        return error is null;
    }

    /// \brief Empties the section; a search still running is ignored.
    protected void Clear()
    {
        _searchVersion++;
        IsSearching = false;
        StatusMessage = null;
        Results.Clear();
    }

    /// \brief Writes on each row the zones of the deck that have the card.
    private void MarkAddedCards()
    {
        var zones = (Session.Deck?.Entries ?? []).ToLookup(entry => entry.OracleId, entry => entry.Zone);
        foreach (var row in Results)
        {
            var added = zones[row.Card.OracleId].Distinct().ToArray();
            row.AddedTo = added.Length == 0 ? null : "✓ " + string.Join(", ", added);
        }
    }

    [RelayCommand]
    private Task AddToMainboardAsync(SimilarCardRow? row) => AddAsync(row, DeckZone.Mainboard);

    [RelayCommand]
    private Task AddToSideboardAsync(SimilarCardRow? row) => AddAsync(row, DeckZone.Sideboard);

    [RelayCommand]
    private Task AddToConsideringAsync(SimilarCardRow? row) => AddAsync(row, DeckZone.Considering);

    /// \brief Adds one copy of a suggested card, in its cheapest printing.
    private async Task AddAsync(SimilarCardRow? row, DeckZone zone)
    {
        if (row is null || Session.Deck is not { } deck)
        {
            return;
        }

        var cheapest = CheapestPrinting.Of(await _printings.GetPrintingsForCardAsync(Guid.Parse(row.Card.OracleId)));
        if (!ReferenceEquals(deck, Session.Deck))
        {
            return; // another deck was opened meanwhile
        }

        if (cheapest is null)
        {
            StatusMessage = $"{row.Card.Name} has no known printing and cannot be added.";
            return;
        }

        Session.Add(row.Card, cheapest, zone);
        StatusMessage = null;
    }
}
