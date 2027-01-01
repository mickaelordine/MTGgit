using System.Collections.ObjectModel;
using System.Globalization;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CommanderDeckBuilder.UI;

/// \brief The Similar section: the cards whose text does the same as a chosen card's, within the deck's color identity.
public sealed partial class SimilarCardsViewModel : CardSuggestionsViewModel
{
    private readonly ICardSimilarityService _similarity;
    private string? _sourceOracleId;

    /// \brief Creates the Similar section.
    /// \param session The open-deck session.
    /// \param similarity Finds the similar cards.
    /// \param printings The printing catalog, used to pick the printing of an added card.
    public SimilarCardsViewModel(DeckSession session, ICardSimilarityService similarity, IPrintingService printings)
        : base(session, printings)
    {
        ArgumentNullException.ThrowIfNull(similarity);
        _similarity = similarity;
    }

    /// <inheritdoc />
    public override string Name => "Similar";

    /// <inheritdoc />
    public override string Title => "Cards with a similar effect";

    /// \brief Gets the name of the card whose similar cards are shown.
    [ObservableProperty]
    private string? _sourceName;

    /// \brief Gets the effects of the chosen card; requiring some keeps only the cards that have them all.
    public ObservableCollection<SimilarEffect> Effects { get; } = [];

    /// \brief Gets the search started by the latest change of the required effects (completed when idle).
    public Task Update { get; private set; } = Task.CompletedTask;

    /// \brief Shows the cards similar to a card of the deck.
    /// \param entry The chosen card.
    public Task ShowAsync(DeckCardEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        Clear();
        _sourceOracleId = entry.OracleId;
        SourceName = entry.CardName;
        Effects.Clear();
        return SearchAsync();
    }

    /// \brief Searches with the required effects.
    private async Task SearchAsync()
    {
        if (_sourceOracleId is not { } oracleId)
        {
            return;
        }

        SimilarCards? similar = null;
        var request = new SimilarCardsRequest(oracleId, Session.EffectiveColorIdentity)
        {
            ExcludedOracleIds = Session.Deck?.Entries.Select(entry => entry.OracleId).Distinct().ToArray() ?? [],
            RequiredEffects = Effects.Where(effect => effect.IsRequired).Select(effect => effect.Name).ToArray(),
        };
        var shown = await SearchAsync(
            async () => (similar = await _similarity.FindSimilarAsync(request))?.Cards,
            $"{SourceName} is not in the card database.",
            "No similar cards in this deck's colors.");
        if (shown && Effects.Count == 0)
        {
            foreach (var effect in similar?.Effects ?? [])
            {
                Effects.Add(new SimilarEffect(effect, () => Update = SearchAsync()));
            }
        }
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
        ScoreText = similar.Score <= 0 ? string.Empty : Math.Round(similar.Score * 100, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) + "%";
        EffectsText = string.Join(" · ", similar.SharedEffects);
        var facts = similar.Facts;
        DetailsText = string.Join("  ·  ", new[]
        {
            similar.Card.TypeLine,
            string.Create(CultureInfo.InvariantCulture, $"MV {similar.Card.ManaValue:0.##}"),
            facts is null || facts.Price == CardPrice.None ? null : PriceFormat.Card(facts.Price),
            facts?.IsGameChanger == true ? "Game Changer" : null,
            facts?.IsNew == true ? "New" : null,
            facts?.IsRareGem == true ? "Rare gem" : null,
        }.OfType<string>());
        ComboText = facts?.ComboWith.Count > 0 ? "⚠ Two-card combo with " + string.Join(", ", facts.ComboWith) : null;
    }

    /// \brief Gets the card.
    public CardSearchResult Card { get; }

    /// \brief Gets how good the card is ("93%"); empty when the cards were only filtered.
    public string ScoreText { get; }

    /// \brief Gets the effects in common ("Draw · Tax"); empty when only the wording is similar.
    public string EffectsText { get; }

    /// \brief Gets the type line, the mana value and, from ScryLens, the price and what is special about the card.
    public string DetailsText { get; }

    /// \brief Gets the cards of the deck it makes a two-card combo with, or null.
    public string? ComboText { get; }

    /// \brief Gets the zones the card was added to ("✓ Sideboard"), or null while it is not in the deck.
    [ObservableProperty]
    private string? _addedTo;
}
