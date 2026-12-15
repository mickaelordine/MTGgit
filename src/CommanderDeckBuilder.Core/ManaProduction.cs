namespace CommanderDeckBuilder.Core;

/// \brief The mana sources of one color in the Mainboard.
/// \param Color W, U, B, R, G, or C for colorless mana.
/// \param Sources The sources (copies counted): the lands first, then the nonland cards of mana value 0…7 and 8+.
public sealed record ColorProduction(char Color, IReadOnlyList<int> Sources)
{
    /// \brief Gets the sources of the color, lands and nonland cards together.
    public int Total => Sources.Sum();
}

/// \brief The mana the deck produces, per color and mana value of the source: the other side of the mana curve.
/// \details Counts cards, not amounts: Sol Ring is one colorless source, a dual land one source of each of its colors.
public static class ManaProduction
{
    /// \brief The symbols of mana a card can produce, in the order shown (WUBRG, then colorless).
    public const string Symbols = ManaPips.Wubrg + "C";

    /// \brief Counts the mana sources of the Mainboard.
    /// \param deck The deck.
    /// \param producedMana The mana each card can produce ("WU", "C") by oracle id; a card missing here makes none.
    /// \return One line per color produced, in the order of Symbols.
    public static IReadOnlyList<ColorProduction> Of(Deck deck, IReadOnlyDictionary<string, string> producedMana)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(producedMana);
        var production = Symbols.ToDictionary(symbol => symbol, _ => new int[DeckManaProfile.CurveTop + 2]);
        foreach (var entry in deck.Entries.Where(entry => entry.Zone == DeckZone.Mainboard))
        {
            var column = DeckManaProfile.IsLand(entry.CardTypeLine) ? 0 : DeckManaProfile.BucketOf(entry.ManaValue) + 1;
            foreach (var symbol in producedMana.GetValueOrDefault(entry.OracleId, string.Empty).Distinct().Where(production.ContainsKey))
            {
                production[symbol][column] += entry.Quantity;
            }
        }

        return Symbols.Select(symbol => new ColorProduction(symbol, production[symbol])).Where(line => line.Total > 0).ToArray();
    }
}
