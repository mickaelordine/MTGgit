using System.Globalization;
using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.UI;

/// \brief How prices are written on screen ("€1.20 · $1.50").
public static class PriceFormat
{
    /// \brief Writes a printing's price: the known currencies, or "No price".
    public static string Card(CardPrice price)
    {
        var parts = new[] { Amount("€", price.Eur), Amount("$", price.Usd) }.OfType<string>().ToArray();
        return parts.Length == 0 ? "No price" : string.Join(" · ", parts);
    }

    /// \brief Writes a deck's price, with how many cards have no price when some do not.
    public static string Deck(DeckPrice price)
    {
        ArgumentNullException.ThrowIfNull(price);
        var text = $"Deck {Amount("€", price.Eur)} · {Amount("$", price.Usd)}";
        return price.CardsWithoutPrice switch
        {
            0 => text,
            1 => $"{text} · 1 card without price",
            var count => $"{text} · {count} cards without price",
        };
    }

    private static string? Amount(string currency, decimal? value) =>
        value is { } amount ? currency + amount.ToString("0.00", CultureInfo.InvariantCulture) : null;
}
