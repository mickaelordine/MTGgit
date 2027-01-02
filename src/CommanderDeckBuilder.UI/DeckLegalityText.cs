using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.UI;

/// \brief Words the legality of a deck for the header.
public static class DeckLegalityText
{
    /// \brief Writes the line: "✓ Legal", or what is wrong ("98/100 · 1 banned · 2 off-color").
    public static string Line(DeckLegality legality)
    {
        ArgumentNullException.ThrowIfNull(legality);
        return legality.IsLegal
            ? "✓ Legal"
            : string.Join(" · ", new[]
            {
                legality.CardCount == DeckLegality.DeckSize ? null : $"{legality.CardCount}/{DeckLegality.DeckSize}",
                Count(legality.Banned, "banned"),
                Count(legality.NotLegal, "not legal"),
                Count(legality.OffColor, "off-color"),
                Count(legality.TooManyCopies, "over the copy limit"),
            }.OfType<string>());
    }

    /// \brief Writes the explanation with the card names, one reason per line (tool tip).
    public static string Details(DeckLegality legality)
    {
        ArgumentNullException.ThrowIfNull(legality);
        return string.Join(Environment.NewLine, new[]
        {
            $"{legality.CardCount} cards of {DeckLegality.DeckSize} (Commander and Mainboard)",
            legality.IsLegal ? "No banned card, all in the Commander's colors and within the copy limit" : null,
            List("Banned in Commander", legality.Banned),
            List("Not legal in Commander", legality.NotLegal),
            List("Outside the Commander's colors", legality.OffColor),
            List("Too many copies", legality.TooManyCopies),
        }.OfType<string>());
    }

    private static string? Count(IReadOnlyList<string> cards, string problem) => cards.Count == 0 ? null : $"{cards.Count} {problem}";

    private static string? List(string title, IReadOnlyList<string> cards) => cards.Count == 0 ? null : $"{title}: {string.Join(", ", cards)}";
}
