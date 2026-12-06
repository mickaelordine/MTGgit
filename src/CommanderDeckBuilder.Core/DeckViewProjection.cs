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

        // The Commander cards always form the first group, whatever the grouping mode.
        var commanders = deck.Entries.Where(entry => entry.Zone == DeckZone.Commander).ToArray();
        var commanderGroup = commanders.Length == 0 ? [] : new[] { new DeckViewGroup(CommanderGroupName, commanders) };
        var others = deck.Entries.Where(entry => entry.Zone != DeckZone.Commander);

        if (!tagsEnabled)
        {
            return commanderGroup.Concat(others
                .GroupBy(GetCategory)
                .OrderBy(group => Array.IndexOf(DisplayOrder, group.Key))
                .Select(group => new DeckViewGroup(group.Key, group.ToArray())))
                .ToArray();
        }

        return commanderGroup.Concat(others
            .SelectMany(GroupKeysFor)
            .GroupBy(pair => (pair.Key, pair.UntaggedOrder))
            .OrderBy(group => group.Key.UntaggedOrder)
            .ThenBy(group => group.Key.Key, StringComparer.Ordinal)
            .Select(group => new DeckViewGroup(group.Key.Key, group.Select(pair => pair.Entry).ToArray())))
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
    IReadOnlyCollection<DeckCardEntry> Entries);
