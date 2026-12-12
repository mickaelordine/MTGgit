namespace CommanderDeckBuilder.Core;

/// \brief What the cards of a deck-view group are ordered by.
public enum DeckCardOrder
{
    /// \brief Mana value, then name.
    ManaValue,

    /// \brief Card name (alphabetical).
    Name,

    /// \brief Price of the selected printing, then name; cards without a price always go last.
    Price,
}

/// \brief How the cards inside every deck-view group are ordered.
/// \param Order What the cards are ordered by.
/// \param Descending True for the highest (or last in the alphabet) first.
public sealed record DeckCardSort(DeckCardOrder Order, bool Descending)
{
    /// \brief Gets the default order: mana value, lowest first (the curve).
    public static DeckCardSort Default { get; } = new(DeckCardOrder.ManaValue, Descending: false);

    /// \brief Orders entries; ties are broken by name (ascending), then by printing, so the order is stable.
    /// \param entries The entries of one group.
    /// \param price The price of an entry's selected printing, or null when unknown (only used by the Price order).
    /// \return The ordered entries.
    public DeckCardEntry[] Apply(IEnumerable<DeckCardEntry> entries, Func<DeckCardEntry, decimal?>? price = null)
    {
        ArgumentNullException.ThrowIfNull(entries);

        // Cards without a price close the list in both directions (only the Price order has missing keys).
        var withMissingLast = entries.OrderBy(entry => Order == DeckCardOrder.Price && PriceOf(entry) is null);
        var ordered = Order switch
        {
            DeckCardOrder.Name => ThenBy(withMissingLast, entry => entry.CardName, StringComparer.OrdinalIgnoreCase),
            DeckCardOrder.Price => ThenBy(withMissingLast, entry => PriceOf(entry) ?? 0m, Comparer<decimal>.Default),
            _ => ThenBy(withMissingLast, entry => entry.ManaValue, Comparer<decimal>.Default),
        };
        return ordered
            .ThenBy(entry => entry.CardName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.SelectedPrintingScryfallId, StringComparer.Ordinal)
            .ToArray();

        decimal? PriceOf(DeckCardEntry entry) => price?.Invoke(entry);
    }

    private IOrderedEnumerable<DeckCardEntry> ThenBy<TKey>(
        IOrderedEnumerable<DeckCardEntry> entries,
        Func<DeckCardEntry, TKey> key,
        IComparer<TKey> comparer) =>
        Descending ? entries.ThenByDescending(key, comparer) : entries.ThenBy(key, comparer);
}
