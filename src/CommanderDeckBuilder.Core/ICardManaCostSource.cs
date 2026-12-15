namespace CommanderDeckBuilder.Core;

/// \brief Gives the mana costs of cards and the mana they produce (from the local catalog), for the deck statistics.
public interface ICardManaCostSource
{
    /// \brief Reads the mana costs of cards.
    /// \param oracleIds The cards.
    /// \param cancellationToken Cancels the read.
    /// \return The mana cost of every card the catalog knows and that has one, by oracle id.
    Task<IReadOnlyDictionary<string, string>> GetManaCostsAsync(IReadOnlyCollection<string> oracleIds, CancellationToken cancellationToken = default);

    /// \brief Reads the mana cards can produce.
    /// \param oracleIds The cards.
    /// \param cancellationToken Cancels the read.
    /// \return The symbols ("WU", "C") of every card the catalog knows that produces mana, by oracle id.
    Task<IReadOnlyDictionary<string, string>> GetProducedManaAsync(IReadOnlyCollection<string> oracleIds, CancellationToken cancellationToken = default);
}
