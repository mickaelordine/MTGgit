namespace CommanderDeckBuilder.Core;

/// \brief Why the catalog says a card cannot be played in Commander.
public enum CardBan
{
    /// \brief The card is on the Commander ban list.
    Banned,

    /// \brief The card is not legal in Commander for another reason (e.g. acorn or digital-only cards).
    NotLegal,
}

/// \brief Tells which cards cannot be played in Commander (from the local catalog).
public interface ICardLegalitySource
{
    /// \brief Looks the cards up.
    /// \param oracleIds The cards.
    /// \param cancellationToken Cancels the lookup.
    /// \return The cards that cannot be played; legal and unknown cards are left out.
    Task<IReadOnlyDictionary<string, CardBan>> GetBansAsync(IReadOnlyCollection<string> oracleIds, CancellationToken cancellationToken = default);
}

/// \brief Whether a deck can be played: 100 cards, none banned, all in the color identity and within the copy limit.
/// \details Only the played cards (Commander and Mainboard) are looked at.
/// \param CardCount The number of played cards.
/// \param Banned The names of the banned cards.
/// \param NotLegal The names of the cards not legal for another reason.
/// \param OffColor The names of the cards outside the color identity.
/// \param TooManyCopies The names of the cards beyond the copy limit.
public sealed record DeckLegality(
    int CardCount,
    IReadOnlyList<string> Banned,
    IReadOnlyList<string> NotLegal,
    IReadOnlyList<string> OffColor,
    IReadOnlyList<string> TooManyCopies)
{
    /// \brief The cards of a complete deck, Commander included.
    public const int DeckSize = 100;

    /// \brief Gets whether the deck can be played as it is.
    public bool IsLegal =>
        CardCount == DeckSize && Banned.Count + NotLegal.Count + OffColor.Count + TooManyCopies.Count == 0;

    /// \brief Checks a deck.
    /// \param deck The deck.
    /// \param bans The cards that cannot be played, by Oracle id.
    /// \return The result.
    public static DeckLegality Of(Deck deck, IReadOnlyDictionary<string, CardBan> bans)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(bans);
        var played = PlayedEntries(deck).ToArray();
        string[] Names(Func<DeckCardEntry, bool> matches) =>
            played.Where(matches).Select(entry => entry.CardName).Distinct(StringComparer.Ordinal).Order(StringComparer.OrdinalIgnoreCase).ToArray();
        bool Is(DeckCardEntry entry, CardBan ban) => bans.TryGetValue(entry.OracleId, out var found) && found == ban;
        int CopiesOf(DeckCardEntry entry) => played.Where(other => other.OracleId == entry.OracleId).Sum(other => other.Quantity);

        return new DeckLegality(
            played.Sum(entry => entry.Quantity),
            Names(entry => Is(entry, CardBan.Banned)),
            Names(entry => Is(entry, CardBan.NotLegal)),
            Names(entry => entry.HasColorIdentityViolation),
            Names(entry => DeckValidationService.ExceedsCopyLimit(entry, CopiesOf(entry))));
    }

    /// \brief Gets the entries that are played: Commander and Mainboard.
    /// \param deck The deck.
    /// \return The entries.
    public static IEnumerable<DeckCardEntry> PlayedEntries(Deck deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        return deck.Entries.Where(entry => entry.Zone is DeckZone.Commander or DeckZone.Mainboard);
    }
}
