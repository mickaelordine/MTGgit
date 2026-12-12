namespace CommanderDeckBuilder.Core;

/// \brief The global tags (#!) of the whole library: they are offered in every deck.
public static class GlobalTags
{
    /// \brief Collects the global tags known anywhere: on the cards of every deck and in every recorded use.
    /// \param usages Every recorded tag use.
    /// \param libraryTags Every tag on the cards of the saved decks (local ones are ignored).
    /// \param hidden The tags taken out of the suggestions (normalized), or null.
    /// \return The distinct global tags that are not hidden, ordinally sorted.
    public static IReadOnlyList<string> From(IEnumerable<TagUsage> usages, IEnumerable<string> libraryTags, IEnumerable<string>? hidden = null)
    {
        ArgumentNullException.ThrowIfNull(usages);
        ArgumentNullException.ThrowIfNull(libraryTags);
        return usages.Where(usage => usage.IsGlobal).Select(usage => usage.Tag)
            .Concat(libraryTags.Select(text => Tag.TryParse(text, out var tag, out _) && tag.Scope == TagScope.Global ? tag.Value : null).OfType<string>())
            .Except(hidden ?? [], StringComparer.Ordinal)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();
    }
}
