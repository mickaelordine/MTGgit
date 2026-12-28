using System.Collections.ObjectModel;
using System.Globalization;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The Similar section: the cards whose text does the same as a chosen card's, within the deck's color identity.
public sealed partial class SimilarCardsViewModel : ObservableObject
{
    private readonly DeckSession _session;
    private readonly ICardSimilarityService _similarity;
    private readonly IPrintingService _printings;
    private string? _sourceOracleId;
    private long _searchVersion;

    /// \brief Creates the Similar section.
    /// \param session The open-deck session.
    /// \param similarity Finds the similar cards.
    /// \param printings The printing catalog, used to pick the printing of an added card.
    public SimilarCardsViewModel(DeckSession session, ICardSimilarityService similarity, IPrintingService printings)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(similarity);
        ArgumentNullException.ThrowIfNull(printings);
        _session = session;
        _similarity = similarity;
        _printings = printings;
        _session.Changed += (_, _) => MarkAddedCards();
    }

    /// \brief Gets the section name shown in the switcher.
    public string Name => "Similar";

    /// \brief Gets the switcher tool tip.
    public string Title => "Cards with a similar effect";

    /// \brief Gets no card count: the switcher shows no badge for this section.
    public int? CardCount => null;

    /// \brief Gets the name of the card whose similar cards are shown.
    [ObservableProperty]
    private string? _sourceName;

    /// \brief Gets whether a search is running (the first one reads the text of every card).
    [ObservableProperty]
    private bool _isSearching;

    /// \brief Gets why nothing is shown or why a card was not added, or null.
    [ObservableProperty]
    private string? _statusMessage;

    /// \brief Gets the effects of the chosen card; requiring some keeps only the cards that have them all.
    public ObservableCollection<SimilarEffect> Effects { get; } = [];

    /// \brief Gets the similar cards, closest first.
    public ObservableCollection<SimilarCardRow> Results { get; } = [];

    /// \brief Gets the search started by the latest change of the required effects (completed when idle).
    public Task Update { get; private set; } = Task.CompletedTask;

    /// \brief Shows the cards similar to a card of the deck.
    /// \param entry The chosen card.
    public Task ShowAsync(DeckCardEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        _sourceOracleId = entry.OracleId;
        SourceName = entry.CardName;
        Effects.Clear();
        Results.Clear();
        return SearchAsync();
    }

    /// \brief Searches with the required effects; an older search still running is ignored.
    private async Task SearchAsync()
    {
        if (_sourceOracleId is not { } oracleId)
        {
            return;
        }

        var version = ++_searchVersion;
        IsSearching = true;
        StatusMessage = null;
        SimilarCards? similar = null;
        string? error = null;
        try
        {
            similar = await _similarity.FindSimilarAsync(new SimilarCardsRequest(oracleId, _session.EffectiveColorIdentity)
            {
                ExcludedOracleIds = _session.Deck?.Entries.Select(entry => entry.OracleId).Distinct().ToArray() ?? [],
                RequiredEffects = Effects.Where(effect => effect.IsRequired).Select(effect => effect.Name).ToArray(),
            });
        }
        catch (Exception exception)
        {
            error = $"The search failed: {exception.Message}";
        }

        if (version != _searchVersion)
        {
            return;
        }

        IsSearching = false;
        Show(similar);
        StatusMessage = error
            ?? (similar is null ? $"{SourceName} is not in the card database."
                : Results.Count == 0 ? "No similar cards in this deck's colors."
                : null);
    }

    private void Show(SimilarCards? similar)
    {
        if (Effects.Count == 0)
        {
            foreach (var effect in similar?.Effects ?? [])
            {
                Effects.Add(new SimilarEffect(effect, () => Update = SearchAsync()));
            }
        }

        Results.Clear();
        // A Commander without a card in the deck (no known printing) is not among the excluded entries.
        foreach (var card in (similar?.Cards ?? []).Where(card => _session.Deck?.IsCommanderCard(card.Card.OracleId, card.Card.Name) != true))
        {
            Results.Add(new SimilarCardRow(card));
        }

        MarkAddedCards();
    }

    /// \brief Writes on each row the zones of the deck that have the card.
    private void MarkAddedCards()
    {
        var zones = (_session.Deck?.Entries ?? []).ToLookup(entry => entry.OracleId, entry => entry.Zone);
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

    /// \brief Adds one copy of a similar card, in its cheapest printing.
    private async Task AddAsync(SimilarCardRow? row, DeckZone zone)
    {
        if (row is null || _session.Deck is not { } deck)
        {
            return;
        }

        var cheapest = CheapestPrinting.Of(await _printings.GetPrintingsForCardAsync(Guid.Parse(row.Card.OracleId)));
        if (!ReferenceEquals(deck, _session.Deck))
        {
            return; // another deck was opened meanwhile
        }

        if (cheapest is null)
        {
            StatusMessage = $"{row.Card.Name} has no known printing and cannot be added.";
            return;
        }

        _session.Add(row.Card, cheapest, zone);
        StatusMessage = null;
    }
}

/// \brief An effect of the chosen card, as a filter of its similar cards.
public sealed partial class SimilarEffect : ObservableObject
{
    private readonly Action _changed;

    /// \brief Creates the filter, not required.
    /// \param name The effect name.
    /// \param changed Called when IsRequired changes.
    public SimilarEffect(string name, Action changed)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(changed);
        Name = name;
        _changed = changed;
    }

    /// \brief Gets the effect name.
    public string Name { get; }

    /// \brief Gets or sets whether the similar cards must have this effect.
    [ObservableProperty]
    private bool _isRequired;

    partial void OnIsRequiredChanged(bool value) => _changed();
}

/// \brief One similar card in the list.
public sealed partial class SimilarCardRow : ObservableObject
{
    /// \brief Creates the row.
    /// \param similar The similar card.
    public SimilarCardRow(SimilarCard similar)
    {
        ArgumentNullException.ThrowIfNull(similar);
        Card = similar.Card;
        ScoreText = Math.Round(similar.Score * 100, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) + "%";
        EffectsText = string.Join(" · ", similar.SharedEffects);
        DetailsText = string.Create(CultureInfo.InvariantCulture, $"{similar.Card.TypeLine}  ·  MV {similar.Card.ManaValue:0.##}");
    }

    /// \brief Gets the card.
    public CardSearchResult Card { get; }

    /// \brief Gets how similar the card is ("93%").
    public string ScoreText { get; }

    /// \brief Gets the effects in common ("Draw · Tax"); empty when only the wording is similar.
    public string EffectsText { get; }

    /// \brief Gets the type line and mana value.
    public string DetailsText { get; }

    /// \brief Gets the zones the card was added to ("✓ Sideboard"), or null while it is not in the deck.
    [ObservableProperty]
    private string? _addedTo;
}
