namespace CommanderDeckBuilder.Core;

/// <summary>
/// Provides card-printing lookup operations.
/// </summary>
public interface IPrintingService
{
    /// <summary>
    /// Gets every released printing for an Oracle card.
    /// </summary>
    /// <param name="oracleId">The Oracle card identifier.</param>
    /// <returns>The printings associated with the Oracle card.</returns>
    Task<IReadOnlyList<CardPrinting>> GetPrintingsForCardAsync(Guid oracleId);
    /// <summary>
    /// Checks whether a Scryfall printing belongs to an Oracle card.
    /// </summary>
    /// <param name="oracleId">The Oracle card identifier.</param>
    /// <param name="scryfallId">The Scryfall printing identifier.</param>
    /// <returns>True when the printing belongs to the Oracle card.</returns>
    Task<bool> IsPrintingForCardAsync(Guid oracleId, Guid scryfallId);

    /// \brief Gets the prices of several printings at once (e.g. every card of a deck).
    /// \param scryfallIds The printings.
    /// \return The price of every known printing; unknown printings are left out.
    Task<IReadOnlyDictionary<Guid, CardPrice>> GetPricesAsync(IEnumerable<Guid> scryfallIds);
}

/// <summary>
/// Represents one released printing of an Oracle card.
/// </summary>
/// <param name="BackImageUriNormal">The picture of the back face of a double-faced card, or null for a card with one picture.</param>
public sealed record CardPrinting(
    Guid ScryfallId,
    string SetCode,
    string SetName,
    string CollectorNumber,
    DateOnly? ReleasedAt,
    string? ImageUriNormal,
    string? ImageUriArtCrop,
    CardPrice Price = default,
    string? BackImageUriNormal = null);
