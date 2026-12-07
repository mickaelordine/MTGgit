namespace CommanderDeckBuilder.Core;

/// \brief The market price of one printing (non-foil), as given by the last catalog sync.
/// \param Eur The price in euros (Cardmarket), or null when unknown.
/// \param Usd The price in US dollars (TCGplayer), or null when unknown.
public readonly record struct CardPrice(decimal? Eur, decimal? Usd)
{
    /// \brief Gets the price of a printing nobody sells a price for.
    public static CardPrice None => default;
}

/// \brief What a deck costs: every copy at the price of its selected printing, per currency.
/// \param Eur The euro total.
/// \param Usd The dollar total.
/// \param CardsWithoutPrice How many copies have no euro price (they count 0).
public sealed record DeckPrice(decimal Eur, decimal Usd, int CardsWithoutPrice)
{
    /// \brief Gets the entries of the deck being played: the Commander and the Mainboard (Sideboard and Considering are left out).
    /// \param deck The deck.
    public static IReadOnlyList<DeckCardEntry> PricedEntries(Deck deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        return deck.Entries.Where(entry => entry.Zone is DeckZone.Commander or DeckZone.Mainboard).ToArray();
    }

    /// \brief Prices the deck being played.
    /// \param deck The deck.
    /// \param priceOfPrinting Gives the price of a printing (by its Scryfall id).
    /// \return The totals.
    public static DeckPrice Of(Deck deck, Func<string, CardPrice> priceOfPrinting)
    {
        ArgumentNullException.ThrowIfNull(priceOfPrinting);
        return Of(PricedEntries(deck).Select(entry => (entry.Quantity, priceOfPrinting(entry.SelectedPrintingScryfallId))));
    }

    /// \brief Sums the copies of a deck.
    /// \param copies Each entry's quantity and the price of its printing.
    /// \return The totals.
    public static DeckPrice Of(IEnumerable<(int Quantity, CardPrice Price)> copies)
    {
        ArgumentNullException.ThrowIfNull(copies);
        decimal eur = 0, usd = 0;
        var withoutPrice = 0;
        foreach (var (quantity, price) in copies)
        {
            eur += quantity * (price.Eur ?? 0);
            usd += quantity * (price.Usd ?? 0);
            withoutPrice += price.Eur is null ? quantity : 0;
        }

        return new DeckPrice(eur, usd, withoutPrice);
    }
}
