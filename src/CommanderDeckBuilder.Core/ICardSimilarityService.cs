namespace CommanderDeckBuilder.Core;

/// \brief Finds the cards that do something similar to a chosen card, by their rules text.
public interface ICardSimilarityService
{
    /// \brief Finds the similar cards.
    /// \param request The chosen card and the filters.
    /// \param cancellationToken Cancels the read of the catalog.
    /// \return The similar cards, closest first, or null when the catalog does not know the chosen card.
    Task<SimilarCards?> FindSimilarAsync(SimilarCardsRequest request, CancellationToken cancellationToken = default);
}

/// \brief What similar cards are looked for.
/// \param OracleId The chosen card.
/// \param CommanderIdentity The deck's color identity: only cards within it are found.
public sealed record SimilarCardsRequest(string OracleId, ColorIdentity CommanderIdentity)
{
    /// \brief Gets the cards never to suggest (e.g. those already in the deck).
    public IReadOnlyCollection<string> ExcludedOracleIds { get; init; } = [];

    /// \brief Gets the effects (see CardEffects) every found card must have.
    public IReadOnlyCollection<string> RequiredEffects { get; init; } = [];

    /// \brief Gets how many cards are returned at most.
    public int Limit { get; init; } = 60;
}

/// \brief The cards similar to a chosen one.
/// \param Effects The effects recognized in the chosen card.
/// \param Cards The similar cards, closest first.
public sealed record SimilarCards(IReadOnlyList<string> Effects, IReadOnlyList<SimilarCard> Cards);

/// \brief A card similar to the chosen one.
/// \param Card The card.
/// \param Score How similar it is, from 0 to 1.
/// \param SharedEffects The effects both cards have.
public sealed record SimilarCard(CardSearchResult Card, double Score, IReadOnlyList<string> SharedEffects)
{
    /// \brief Gets what ScryLens knows about the card, or null when the card was not found by ScryLens.
    public ScryLensFacts? Facts { get; init; }
}

/// \brief What ScryLens knows about a card, at the date of its data.
/// \param Price The price.
/// \param IsGameChanger Whether the card is on the Game Changers list.
/// \param IsRareGem Whether few decks play it.
/// \param IsNew Whether it is a recent card, never printed before.
/// \param ComboWith The cards of the deck it makes a two-card combo with.
public sealed record ScryLensFacts(CardPrice Price, bool IsGameChanger, bool IsRareGem, bool IsNew, IReadOnlyList<string> ComboWith);
