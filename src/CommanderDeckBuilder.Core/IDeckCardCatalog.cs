namespace CommanderDeckBuilder.Core;

/// \brief A catalog card in one specific printing.
/// \param Card The Oracle-level card data.
/// \param Printing The printing.
public sealed record CatalogCard(CardSearchResult Card, CardPrinting Printing);

/// \brief Finds the cards of a pasted deck list in the local catalog.
public interface IDeckCardCatalog
{
    /// \brief Finds a printing by set code (any case) and collector number.
    /// \param setCode The set code, e.g. "CMM".
    /// \param collectorNumber The collector number, e.g. "214".
    /// \param cancellationToken Cancels the lookup.
    /// \return The card in that printing, or null when it is unknown.
    Task<CatalogCard?> FindPrintingAsync(string setCode, string collectorNumber, CancellationToken cancellationToken = default);

    /// \brief Finds a card by its exact name (accents and case ignored; one face of a two-faced card is enough).
    /// \param name The card name.
    /// \param cancellationToken Cancels the lookup.
    /// \return The card in its cheapest printing (see CheapestPrinting), or null when it is unknown or has no printing.
    Task<CatalogCard?> FindByNameAsync(string name, CancellationToken cancellationToken = default);
}
