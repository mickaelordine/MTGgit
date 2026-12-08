namespace CommanderDeckBuilder.Core;

/// \brief A token that a deck's cards can make.
/// \param Name The token name (e.g. "Goblin").
/// \param TypeLine Its type line (e.g. "Token Creature — Goblin").
/// \param PowerToughness Its power/toughness ("1/1"), or null for a noncreature token (or when unknown).
/// \param ScryfallId The token printing's Scryfall id (its picture).
/// \param ImageUri The token picture, or null when unknown.
public sealed record DeckToken(string Name, string TypeLine, string? PowerToughness, string ScryfallId, string? ImageUri);

/// \brief Finds the tokens cards can make, in the local card catalog.
public interface IDeckTokenCatalog
{
    /// \brief Gets the tokens some cards can make.
    /// \param oracleIds The cards.
    /// \param cancellationToken Cancels the lookup.
    /// \return One entry per distinct token, sorted by name.
    Task<IReadOnlyList<DeckToken>> FindTokensAsync(IReadOnlyCollection<string> oracleIds, CancellationToken cancellationToken = default);
}
