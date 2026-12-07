namespace CommanderDeckBuilder.Core;

/// <summary>
/// Maps deck entries into category or tag groups for deck-list presentation.
/// </summary>
public sealed class DeckViewProjection
{
    private static readonly string[] CategoryPriority =
    [
        "Creature",
        "Planeswalker",
        "Battle",
        "Land",
        "Enchantment",
        "Artifact",
        "Instant",
        "Sorcery"
    ];

    /// <summary>
    /// The name of the group holding the Commander cards, always shown first.
    /// </summary>
    public const string CommanderGroupName = "Commander";

    private const string LandCategory = "Land";

    private static readonly string[] DisplayOrder =
    [
        "Creature",
        "Planeswalker",
        "Battle",
        "Artifact",
        "Enchantment",
        "Sorcery",
        "Instant",
        "Land",
        "Other"
    ];

    /// <summary>
    /// Groups cards by category or tags according to tag mode, in display order:
    /// categories Creature, Planeswalker, Battle, Artifact, Enchantment, Sorcery, Instant, Land, Other;
    /// tags by name, then the untagged groups in category order.
    /// </summary>
    public IReadOnlyCollection<DeckViewGroup> GetGroups(Deck deck, bool tagsEnabled)
    {
        ArgumentNullException.ThrowIfNull(deck);

        // The Commander cards always form the first group, whatever the grouping mode (primary Commander first).
        var commanders = deck.Entries.Where(entry => entry.Zone == DeckZone.Commander).ToArray();
        var commanderGroup = commanders.Length == 0 ? [] : new[] { new DeckViewGroup(CommanderGroupName, commanders) };
        var others = deck.Entries.Where(entry => entry.Zone != DeckZone.Commander);

        if (!tagsEnabled)
        {
            return commanderGroup.Concat(others
                .GroupBy(GetCategory)
                .OrderBy(group => Array.IndexOf(DisplayOrder, group.Key))
                .Select(group => new DeckViewGroup(group.Key, InCurveOrder(group)) { IsLand = group.Key == LandCategory }))
                .ToArray();
        }

        return commanderGroup.Concat(others
            .SelectMany(GroupKeysFor)
            .GroupBy(pair => (pair.Key, pair.UntaggedOrder))
            .OrderBy(group => group.Key.UntaggedOrder)
            .ThenBy(group => group.Key.Key, StringComparer.Ordinal)
            .Select(group => new DeckViewGroup(group.Key.Key, InCurveOrder(group.Select(pair => pair.Entry)))
            {
                Tag = group.Key.UntaggedOrder < 0 ? group.Key.Key : null,
                IsLand = group.Key.UntaggedOrder == Array.IndexOf(DisplayOrder, LandCategory),
            }))
            .ToArray();

        // Tagged groups first (order -1, by name), then the untagged ones in category display order.
        IEnumerable<(string Key, int UntaggedOrder, DeckCardEntry Entry)> GroupKeysFor(DeckCardEntry entry)
        {
            if (entry.Tags.Count == 0)
            {
                var category = GetCategory(entry);
                return [($"Untagged: {category}", Array.IndexOf(DisplayOrder, category), entry)];
            }

            return entry.Tags.Select(tag => (tag, -1, entry));
        }
    }

    /// \brief Orders a group's cards from the lowest mana value to the highest, then by name.
    private static DeckCardEntry[] InCurveOrder(IEnumerable<DeckCardEntry> entries) =>
        entries.OrderBy(entry => entry.ManaValue)
            .ThenBy(entry => entry.CardName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(entry => entry.SelectedPrintingScryfallId, StringComparer.Ordinal)
            .ToArray();

    /// <summary>
    /// Filters deck entries by a normalized tag.
    /// </summary>
    public IReadOnlyCollection<DeckCardEntry> FilterByTag(Deck deck, string? tag)
    {
        ArgumentNullException.ThrowIfNull(deck);

        var normalizedTag = Tag.Normalize(tag);
        if (normalizedTag.Length == 0)
        {
            return Array.Empty<DeckCardEntry>();
        }

        return deck.Entries
            .Where(entry => entry.Tags.Contains(normalizedTag, StringComparer.Ordinal))
            .ToArray();
    }

    /// <summary>
    /// Returns the primary category represented by a card type line.
    /// </summary>
    public string GetCategory(DeckCardEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        foreach (var category in CategoryPriority)
        {
            if (entry.CardTypeLine.Contains(category, StringComparison.OrdinalIgnoreCase))
            {
                return category;
            }
        }

        return "Other";
    }
}

/// <summary>
/// Represents one deck-view group and its card entries.
/// </summary>
/// <param name="Name">The displayed group name.</param>
/// <param name="Entries">The entries contained in this group.</param>
public sealed record DeckViewGroup(
    string Name,
    IReadOnlyCollection<DeckCardEntry> Entries)
{
    /// \brief Gets the tag this group stands for (tag grouping only), or null for type, untagged and Commander groups.
    public string? Tag { get; init; }

    /// \brief Gets the title shown on screen: a tag group's tag name without its # or #! prefix, else the group name.
    public string Title => Tag is null ? Name : Core.Tag.Parse(Tag).Name;

    /// \brief Gets whether this is the group of the lands ("Land", or "Untagged: Land" when grouping by tag).
    public bool IsLand { get; init; }

    /// \brief Gets how many cards the group holds (quantities summed).
    public int CardCount => Entries.Sum(entry => entry.Quantity);
}
