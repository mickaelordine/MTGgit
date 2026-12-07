using System.Globalization;
using System.Text;

namespace CommanderDeckBuilder.Core;

/// <summary>
/// Builds the search key of a card name: what the user types is compared with what is stored
/// regardless of case and diacritics, while the card keeps its canonical Scryfall name.
/// </summary>
public static class CardNameNormalizer
{
    /// <summary>
    /// Trims, lower-cases and removes diacritics (<c>Nazgûl</c> → <c>nazgul</c>, <c>Æther</c> → <c>aether</c>).
    /// </summary>
    /// <param name="name">A card name or a search query.</param>
    /// <returns>The search key; empty for blank input.</returns>
    public static string ToSearchKey(string? name) => Normalize(name);

    /// <summary>
    /// Whether a written name means this card: the whole name or one face of a two-faced card, accents and case ignored.
    /// SqliteDeckCardCatalog.FindByNameAsync applies the same rule in SQL.
    /// </summary>
    /// <param name="cardName">The catalog card name, e.g. <c>Delver of Secrets // Insectile Aberration</c>.</param>
    /// <param name="writtenName">The name as written in a deck list.</param>
    /// <returns><see langword="true"/> when the written name is the card's name or one of its faces.</returns>
    public static bool Names(string cardName, string writtenName)
    {
        var cardKey = ToSearchKey(cardName);
        var writtenKey = ToSearchKey(writtenName);
        return cardKey == writtenKey || cardKey.Split(" // ").Contains(writtenKey, StringComparer.Ordinal);
    }

    private static string Normalize(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        var decomposed = name.Trim().ToLowerInvariant()
            .Replace("æ", "ae", StringComparison.Ordinal)
            .Normalize(NormalizationForm.FormD);
        var key = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                key.Append(character);
            }
        }

        return key.ToString().Normalize(NormalizationForm.FormC);
    }
}
