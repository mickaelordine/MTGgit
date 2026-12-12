namespace CommanderDeckBuilder.Core;

/// \brief The card a change is about.
/// \param OracleId The Oracle identifier.
/// \param Name The card name.
/// \param PrintingId The printing of the entry the change is about (the old one for a removed card), or null.
public sealed record DiffCard(string OracleId, string Name, string? PrintingId = null);

/// \brief A card added to or removed from a zone.
public sealed record CardPresenceChange(DiffCard Card, DeckZone Zone, int Quantity);

/// \brief A card whose number of copies changed (Zone is the zone it ends in).
public sealed record CardQuantityChange(DiffCard Card, DeckZone Zone, int OldQuantity, int NewQuantity);

/// \brief A card moved between zones.
public sealed record CardZoneMove(DiffCard Card, DeckZone FromZone, DeckZone ToZone);

/// \brief A card switched to another printing (Scryfall ids).
public sealed record CardPrintingChange(DiffCard Card, string OldPrintingId, string NewPrintingId);

/// \brief A card whose tags changed.
public sealed record CardTagsChange(DiffCard Card, IReadOnlyList<string> AddedTags, IReadOnlyList<string> RemovedTags);

/// \brief The granular difference between two deck states (#8).
public sealed record DeckDiffResult(
    IReadOnlyList<CardPresenceChange> AddedCards,
    IReadOnlyList<CardPresenceChange> RemovedCards,
    IReadOnlyList<CardQuantityChange> QuantityChangedCards,
    IReadOnlyList<CardZoneMove> ZoneMovedCards,
    IReadOnlyList<CardPrintingChange> PrintingChangedCards,
    IReadOnlyList<CardTagsChange> TagsChangedCards)
{
    /// \brief Gets the number of changes of every kind.
    public int Count =>
        AddedCards.Count + RemovedCards.Count + QuantityChangedCards.Count + ZoneMovedCards.Count
        + PrintingChangedCards.Count + TagsChangedCards.Count;

    /// \brief Gets whether the two states are the same.
    public bool IsEmpty => Count == 0;
}

/// \brief Computes structural diffs between deck snapshots.
public interface IDeckDiffService
{
    /// \brief Computes what changed from one deck state to another.
    /// \param baseState The older state (e.g. HEAD).
    /// \param targetState The newer state (e.g. the working copy).
    /// \return The changes.
    DeckDiffResult ComputeDiff(DeckSnapshot baseState, DeckSnapshot targetState);
}

/// \brief Pairs the entries of each card across the two states, then reports what differs in each pair.
/// \details Entries of one card are paired by same printing and zone, then same printing (a move), then same zone
///          (a printing switch), then in order; unpaired entries are additions or removals.
public sealed class DeckDiffService : IDeckDiffService
{
    private static readonly Func<SnapshotEntry, SnapshotEntry, bool>[] PairingRules =
    [
        (left, right) => left.PrintingId == right.PrintingId && left.Zone == right.Zone,
        (left, right) => left.PrintingId == right.PrintingId,
        (left, right) => left.Zone == right.Zone,
        (_, _) => true,
    ];

    /// <inheritdoc />
    public DeckDiffResult ComputeDiff(DeckSnapshot baseState, DeckSnapshot targetState)
    {
        ArgumentNullException.ThrowIfNull(baseState);
        ArgumentNullException.ThrowIfNull(targetState);
        var added = new List<CardPresenceChange>();
        var removed = new List<CardPresenceChange>();
        var quantities = new List<CardQuantityChange>();
        var moves = new List<CardZoneMove>();
        var printings = new List<CardPrintingChange>();
        var tags = new List<CardTagsChange>();

        var oracleIds = baseState.Entries.Select(entry => entry.OracleId)
            .Concat(targetState.Entries.Select(entry => entry.OracleId))
            .Distinct(StringComparer.Ordinal);
        foreach (var oracleId in oracleIds)
        {
            var before = baseState.Entries.Where(entry => entry.OracleId == oracleId).ToList();
            var after = targetState.Entries.Where(entry => entry.OracleId == oracleId).ToList();
            foreach (var rule in PairingRules)
            {
                foreach (var old in before.ToArray())
                {
                    if (after.FirstOrDefault(candidate => rule(old, candidate)) is not { } current)
                    {
                        continue;
                    }

                    before.Remove(old);
                    after.Remove(current);
                    var card = CardOf(current);
                    if (old.Zone != current.Zone)
                    {
                        moves.Add(new CardZoneMove(card, old.Zone, current.Zone));
                    }

                    if (old.PrintingId != current.PrintingId)
                    {
                        printings.Add(new CardPrintingChange(card, old.PrintingId, current.PrintingId));
                    }

                    if (old.Quantity != current.Quantity)
                    {
                        quantities.Add(new CardQuantityChange(card, current.Zone, old.Quantity, current.Quantity));
                    }

                    var addedTags = current.Tags.Except(old.Tags, StringComparer.Ordinal).ToArray();
                    var removedTags = old.Tags.Except(current.Tags, StringComparer.Ordinal).ToArray();
                    if (addedTags.Length > 0 || removedTags.Length > 0)
                    {
                        tags.Add(new CardTagsChange(card, addedTags, removedTags));
                    }
                }
            }

            removed.AddRange(before.Select(entry => new CardPresenceChange(CardOf(entry), entry.Zone, entry.Quantity)));
            added.AddRange(after.Select(entry => new CardPresenceChange(CardOf(entry), entry.Zone, entry.Quantity)));
        }

        return new DeckDiffResult(
            ByName(added, change => change.Card),
            ByName(removed, change => change.Card),
            ByName(quantities, change => change.Card),
            ByName(moves, change => change.Card),
            ByName(printings, change => change.Card),
            ByName(tags, change => change.Card));
    }

    private static DiffCard CardOf(SnapshotEntry entry) => new(entry.OracleId, entry.CardName, entry.PrintingId);

    private static IReadOnlyList<T> ByName<T>(IEnumerable<T> changes, Func<T, DiffCard> card) =>
        changes.OrderBy(change => card(change).Name, StringComparer.OrdinalIgnoreCase).ToArray();
}
