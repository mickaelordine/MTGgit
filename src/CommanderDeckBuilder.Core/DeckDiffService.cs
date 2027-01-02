namespace CommanderDeckBuilder.Core;

/// \brief The card a change is about.
/// \param OracleId The Oracle identifier.
/// \param Name The card name.
/// \param PrintingId The printing of the entry the change is about (the old one for a removed card), or null.
public sealed record DiffCard(string OracleId, string Name, string? PrintingId = null);

/// \brief Copies that came into a zone without the card, or that left a zone with none of it (Quantity of them).
public sealed record CardPresenceChange(DiffCard Card, DeckZone Zone, int Quantity);

/// \brief A card that is still in a zone with more or fewer copies (moved copies are not counted: they are a CardZoneMove).
public sealed record CardQuantityChange(DiffCard Card, DeckZone Zone, int OldQuantity, int NewQuantity);

/// \brief Copies of a card moved between zones.
public sealed record CardZoneMove(DiffCard Card, DeckZone FromZone, DeckZone ToZone, int Quantity);

/// \brief A card whose tags changed (Zone is the zone it is in now).
public sealed record CardTagsChange(DiffCard Card, DeckZone Zone, IReadOnlyList<string> AddedTags, IReadOnlyList<string> RemovedTags);

/// \brief The granular difference between two deck states (#8). A printing switch is no difference (round 20).
public sealed record DeckDiffResult(
    IReadOnlyList<CardPresenceChange> AddedCards,
    IReadOnlyList<CardPresenceChange> RemovedCards,
    IReadOnlyList<CardQuantityChange> QuantityChangedCards,
    IReadOnlyList<CardZoneMove> ZoneMovedCards,
    IReadOnlyList<CardTagsChange> TagsChangedCards)
{
    /// \brief Gets the number of changes of every kind.
    public int Count =>
        AddedCards.Count + RemovedCards.Count + QuantityChangedCards.Count + ZoneMovedCards.Count
        + TagsChangedCards.Count;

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

    /// \brief Whether one card did not change between two states (absent from both counts as the same).
    /// \param left A state.
    /// \param right The other state.
    /// \param oracleId The card.
    /// \return True when the diff of the card is empty.
    bool IsSameCard(DeckSnapshot left, DeckSnapshot right, string oracleId)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return ComputeDiff(DeckSnapshot.FromEntries(left.EntriesOf(oracleId)), DeckSnapshot.FromEntries(right.EntriesOf(oracleId))).IsEmpty;
    }
}

/// \brief Counts the copies of each card zone by zone, all its printings together, and tells moves from additions and removals.
/// \details Copies lost by a zone and gained by another one moved; what is left was added or removed. Only the tags need
///          the entries to be paired: same printing and zone, then same printing, then same zone, then in order.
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
        var tags = new List<CardTagsChange>();

        var baseCards = baseState.Entries.ToLookup(entry => entry.OracleId, StringComparer.Ordinal);
        var targetCards = targetState.Entries.ToLookup(entry => entry.OracleId, StringComparer.Ordinal);
        foreach (var oracleId in baseCards.Concat(targetCards).Select(card => card.Key).Distinct(StringComparer.Ordinal))
        {
            var before = baseCards[oracleId].ToArray();
            var after = targetCards[oracleId].ToArray();
            CompareCopies(before, after, added, removed, quantities, moves);
            CompareTags(before, after, tags);
        }

        return new DeckDiffResult(
            ByName(added, change => change.Card),
            ByName(removed, change => change.Card),
            ByName(quantities, change => change.Card),
            ByName(moves, change => change.Card),
            ByName(tags, change => change.Card));
    }

    private static void CompareCopies(
        SnapshotEntry[] before,
        SnapshotEntry[] after,
        List<CardPresenceChange> added,
        List<CardPresenceChange> removed,
        List<CardQuantityChange> quantities,
        List<CardZoneMove> moves)
    {
        var zones = Enum.GetValues<DeckZone>();
        var gained = zones.ToDictionary(zone => zone, zone => CopiesIn(after, zone) - CopiesIn(before, zone));
        foreach (var from in zones)
        {
            foreach (var to in zones)
            {
                var moved = Math.Min(-gained[from], gained[to]);
                if (moved > 0)
                {
                    moves.Add(new CardZoneMove(CardIn(after, to, before), from, to, moved));
                    gained[from] += moved;
                    gained[to] -= moved;
                }
            }
        }

        foreach (var zone in zones.Where(zone => gained[zone] != 0))
        {
            // The copies there were, moved ones aside.
            var current = CopiesIn(after, zone);
            var old = current - gained[zone];
            if (old == 0)
            {
                added.Add(new CardPresenceChange(CardIn(after, zone, before), zone, current));
            }
            else if (current == 0)
            {
                removed.Add(new CardPresenceChange(CardIn(before, zone, after), zone, old));
            }
            else
            {
                quantities.Add(new CardQuantityChange(CardIn(after, zone, before), zone, old, current));
            }
        }
    }

    private static void CompareTags(SnapshotEntry[] before, SnapshotEntry[] after, List<CardTagsChange> tags)
    {
        var unpaired = after.ToList();
        var left = before.ToList();
        foreach (var rule in PairingRules)
        {
            foreach (var old in left.ToArray())
            {
                if (unpaired.FirstOrDefault(candidate => rule(old, candidate)) is not { } current)
                {
                    continue;
                }

                left.Remove(old);
                unpaired.Remove(current);
                var addedTags = current.Tags.Except(old.Tags, StringComparer.Ordinal).ToArray();
                var removedTags = old.Tags.Except(current.Tags, StringComparer.Ordinal).ToArray();
                if (addedTags.Length > 0 || removedTags.Length > 0)
                {
                    tags.Add(new CardTagsChange(CardOf(current), current.Zone, addedTags, removedTags));
                }
            }
        }
    }

    private static int CopiesIn(SnapshotEntry[] entries, DeckZone zone) => entries.Where(entry => entry.Zone == zone).Sum(entry => entry.Quantity);

    /// \brief The card in the printing it has in a zone, preferably one whose copies there are not in the other state.
    private static DiffCard CardIn(SnapshotEntry[] entries, DeckZone zone, SnapshotEntry[] others) =>
        CardOf(entries.Where(entry => entry.Zone == zone)
            .OrderBy(entry => others.Any(other => other.Zone == zone && other.PrintingId == entry.PrintingId))
            .First());

    private static DiffCard CardOf(SnapshotEntry entry) => new(entry.OracleId, entry.CardName, entry.PrintingId);

    private static IReadOnlyList<T> ByName<T>(IEnumerable<T> changes, Func<T, DiffCard> card) =>
        changes.OrderBy(change => card(change).Name, StringComparer.OrdinalIgnoreCase).ToArray();
}
