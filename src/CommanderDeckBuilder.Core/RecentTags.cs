namespace CommanderDeckBuilder.Core;

/// \brief One use of a tag: it was added to a card of a deck at a given moment.
public sealed record TagUsage
{
    /// \brief Records a tag use.
    /// \param tag The tag text; it is normalized (and must be a valid tag).
    /// \param deckId The deck the tag was used in.
    /// \param usedAt When the tag was used.
    public TagUsage(string tag, Guid deckId, DateTimeOffset usedAt)
    {
        var parsed = Core.Tag.Parse(tag);
        Tag = parsed.Value;
        IsGlobal = parsed.Scope == TagScope.Global;
        DeckId = deckId;
        UsedAt = usedAt;
    }

    /// \brief Gets the normalized tag ("#ramp", "#!staple").
    public string Tag { get; }

    /// \brief Gets the deck the tag was used in.
    public Guid DeckId { get; }

    /// \brief Gets when the tag was used.
    public DateTimeOffset UsedAt { get; }

    /// \brief Gets whether the tag is offered in every deck (#!) rather than only in its own.
    public bool IsGlobal { get; }
}

/// \brief The recent tags offered by "Add Tag": global tags of every deck and local tags of this deck, newest first.
public static class RecentTags
{
    /// \brief The most tags offered.
    public const int Limit = 10;

    /// \brief Gets the recent tags of a deck.
    /// \param usages Every recorded tag use.
    /// \param deckId The deck being edited.
    /// \return At most #Limit distinct tags, most recently used first (ties by name).
    public static IReadOnlyList<string> For(IEnumerable<TagUsage> usages, Guid deckId)
    {
        ArgumentNullException.ThrowIfNull(usages);
        return usages
            .Where(usage => usage.IsGlobal || usage.DeckId == deckId)
            .GroupBy(usage => usage.Tag, StringComparer.Ordinal)
            .Select(group => (Tag: group.Key, LastUsed: group.Max(usage => usage.UsedAt)))
            .OrderByDescending(tag => tag.LastUsed)
            .ThenBy(tag => tag.Tag, StringComparer.Ordinal)
            .Take(Limit)
            .Select(tag => tag.Tag)
            .ToArray();
    }
}

/// \brief Stores tag uses, so recent tags survive restarts and are shared between decks.
public interface ITagUsageStore
{
    /// \brief Records a tag use (the latest use per tag and deck is what counts); a hidden tag is offered again.
    /// \param usage The tag use.
    /// \param cancellationToken Cancels the write.
    Task RecordAsync(TagUsage usage, CancellationToken cancellationToken = default);

    /// \brief Takes a tag out of the suggestions: its uses in every deck are forgotten and it stays hidden until it is
    ///        used again. The cards that carry it keep it.
    /// \param tag The tag (normalized here).
    /// \param cancellationToken Cancels the write.
    Task HideAsync(string tag, CancellationToken cancellationToken = default);

    /// \brief Lists the hidden tags (normalized).
    /// \param cancellationToken Cancels the read.
    /// \return The hidden tags.
    Task<IReadOnlyList<string>> ListHiddenAsync(CancellationToken cancellationToken = default);

    /// \brief Lists every recorded tag use.
    /// \param cancellationToken Cancels the read.
    /// \return The tag uses.
    Task<IReadOnlyList<TagUsage>> ListAsync(CancellationToken cancellationToken = default);
}
