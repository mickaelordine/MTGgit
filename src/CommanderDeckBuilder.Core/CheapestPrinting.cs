namespace CommanderDeckBuilder.Core;

/// \brief Picks the printing the app uses on its own (a card added from the search, a new deck's Commander): the
/// cheapest one.
public static class CheapestPrinting
{
    /// \brief Gets the cheapest printing of a card.
    /// \details A printing costs its euro price, or its dollar price when it has no euro price; printings without any
    ///          price come last. Ties keep the given order (printings are listed newest first).
    /// \param printings The printings of one card.
    /// \return The cheapest printing, or null when there is none.
    public static CardPrinting? Of(IEnumerable<CardPrinting> printings)
    {
        ArgumentNullException.ThrowIfNull(printings);
        // OrderBy is a stable sort: equal prices keep the given (newest first) order.
        return printings
            .OrderBy(printing => CostOf(printing) is null)
            .ThenBy(CostOf)
            .FirstOrDefault();
    }

    private static decimal? CostOf(CardPrinting printing) => printing.Price.Eur ?? printing.Price.Usd;
}
