namespace CommanderDeckBuilder.Core;

/// \brief The card data a playtest copy shows: what the deck card is, not where it is.
/// \param Name The card name.
/// \param OracleId The Scryfall oracle identifier ("" for a token).
/// \param PrintingId The printing whose image is shown ("" for a token).
/// \param TypeLine The type line (e.g. "Basic Land — Island").
/// \param ManaValue The mana value.
/// \param PowerToughness The power/toughness of a token (e.g. "1/1"), or null.
public sealed record PlaytestCardInfo(string Name, string OracleId, string PrintingId, string TypeLine, decimal ManaValue, string? PowerToughness = null);
