namespace CommanderDeckBuilder.Core;

/// \brief One part of a card name shown by Find in deck: highlighted when it matches a word of the query.
/// \param Text The characters of the part, as the name spells them.
/// \param IsMatch Whether the part is highlighted.
public sealed record CardNamePart(string Text, bool IsMatch);

/// \brief Find in deck (Ctrl+F): a card matches when its name holds every word of the query (case and accents
/// ignored); every occurrence of every word is highlighted, as web browsers do.
public static class CardNameFind
{
    /// \brief Tells whether a card name holds every word of a query.
    /// \param name The card name.
    /// \param query The words typed (an empty query matches nothing).
    /// \return True when every word occurs in the name.
    public static bool Matches(string name, string query)
    {
        ArgumentNullException.ThrowIfNull(name);
        var words = WordsOf(query);
        var folded = Fold(name);
        return words.Length > 0 && words.All(word => folded.Contains(word, StringComparison.Ordinal));
    }

    /// \brief Splits a card name into highlighted and plain parts.
    /// \param name The card name.
    /// \param query The words typed.
    /// \return The parts in order; a name that does not match is one plain part.
    public static IReadOnlyList<CardNamePart> Highlight(string name, string query)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (!Matches(name, query))
        {
            return [new CardNamePart(name, false)];
        }

        // Folding keeps one character per character, so positions in the folded name are positions in the name.
        var folded = Fold(name);
        var marked = new bool[name.Length];
        foreach (var word in WordsOf(query))
        {
            for (var start = folded.IndexOf(word, StringComparison.Ordinal); start >= 0; start = folded.IndexOf(word, start + 1, StringComparison.Ordinal))
            {
                Array.Fill(marked, true, start, word.Length);
            }
        }

        var parts = new List<CardNamePart>();
        var partStart = 0;
        for (var index = 1; index <= name.Length; index++)
        {
            if (index == name.Length || marked[index] != marked[partStart])
            {
                parts.Add(new CardNamePart(name[partStart..index], marked[partStart]));
                partStart = index;
            }
        }

        return parts;
    }

    private static string[] WordsOf(string? query) =>
        (query ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(Fold).ToArray();

    /// \brief Lower-cases a text and strips the accents, one character for one character ("Nazgûl" → "nazgul").
    private static string Fold(string text) =>
        string.Create(text.Length, text, static (folded, source) =>
        {
            for (var index = 0; index < source.Length; index++)
            {
                var decomposed = source[index].ToString().Normalize(System.Text.NormalizationForm.FormD);
                folded[index] = char.ToLowerInvariant(decomposed[0]);
            }
        });
}
