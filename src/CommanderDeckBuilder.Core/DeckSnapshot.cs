namespace CommanderDeckBuilder.Core;

/// \brief One entry of a deck snapshot: the card's state plus the card data needed to show or restore it.
/// \param OracleId The Oracle identifier.
/// \param CardName The card name.
/// \param TypeLine The card type line.
/// \param ColorIdentity The card color identity ("B,G"; empty for colorless).
/// \param PrintingId The selected printing (Scryfall id).
/// \param Zone The zone.
/// \param Quantity The number of copies.
/// \param Tags The tags, sorted ordinally.
/// \param ManaValue The card mana value (card data, not versioned; 0 in commits made before it was stored).
public sealed record SnapshotEntry(
    string OracleId,
    string CardName,
    string TypeLine,
    string ColorIdentity,
    string PrintingId,
    DeckZone Zone,
    int Quantity,
    IReadOnlyList<string> Tags,
    decimal ManaValue = 0)
{
    /// \brief Rebuilds the deck entry this snapshot entry describes.
    /// \return A new entry with the same card, printing, zone, quantity and tags.
    public DeckCardEntry ToEntry() =>
        new(OracleId, PrintingId, Quantity, Zone, Tags, new OracleCard(CardName, TypeLine, Core.ColorIdentity.Parse(ColorIdentity), ManaValue));
}

/// \brief The canonical state of a deck's entries at one moment (what a commit stores).
/// \details Canonical: entries sorted by Oracle id, zone and printing, tags sorted, so two decks with the same
///          content give equal snapshots whatever the order of the edits that built them.
public sealed class DeckSnapshot
{
    private DeckSnapshot(IReadOnlyList<SnapshotEntry> entries) => Entries = entries;

    /// \brief Gets the entries in canonical order.
    public IReadOnlyList<SnapshotEntry> Entries { get; }

    /// \brief Takes the snapshot of a deck.
    /// \param deck The deck.
    /// \return Its canonical snapshot.
    public static DeckSnapshot Of(Deck deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        return FromEntries(deck.Entries.Select(entry => new SnapshotEntry(
            entry.OracleId,
            entry.CardName,
            entry.CardTypeLine,
            entry.CardColorIdentity.ToString(),
            entry.SelectedPrintingScryfallId,
            entry.Zone,
            entry.Quantity,
            entry.Tags.ToArray(),
            entry.ManaValue)));
    }

    /// \brief Builds a snapshot from stored entries (e.g. read back from a commit).
    /// \param entries The entries, in any order.
    /// \return The canonical snapshot.
    public static DeckSnapshot FromEntries(IEnumerable<SnapshotEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return new DeckSnapshot(entries
            .Select(entry => entry with { Tags = entry.Tags.Order(StringComparer.Ordinal).ToArray() })
            .OrderBy(entry => entry.OracleId, StringComparer.Ordinal)
            .ThenBy(entry => entry.Zone)
            .ThenBy(entry => entry.PrintingId, StringComparer.Ordinal)
            .ToArray());
    }

    /// \brief Whether two snapshots hold the same stored state (cards, printings, zones, quantities, tags).
    /// \details The card name, type line and identity are catalog data: like the diff, they are not compared.
    /// \param other The other snapshot.
    /// \return True when nothing stored differs (the diff ignores the printings, this does not: they must be saved).
    public bool HasSameEntriesAs(DeckSnapshot other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Entries.Count == other.Entries.Count
            && Entries.Zip(other.Entries).All(pair => IsSameStoredState(pair.First, pair.Second));
    }

    /// \brief Gets the entries of one card, in canonical order (empty when the card is absent).
    /// \param oracleId The card.
    /// \return The card's entries.
    public IReadOnlyList<SnapshotEntry> EntriesOf(string oracleId) => Entries.Where(entry => entry.OracleId == oracleId).ToArray();

    private static bool IsSameStoredState(SnapshotEntry left, SnapshotEntry right) =>
        left.OracleId == right.OracleId
        && left.PrintingId == right.PrintingId
        && left.Zone == right.Zone
        && left.Quantity == right.Quantity
        && left.Tags.SequenceEqual(right.Tags, StringComparer.Ordinal);

    /// \brief Lists the entries of a deck whose card changed in their zone since this snapshot, and how.
    /// \details A card is compared zone by zone, all its printings together, so every entry of a changed card in a zone
    ///          is listed. Tags and printings are not compared (alone they are no change of the card); Commanders are never listed.
    ///          More copies outside the Mainboard are Removed when the Mainboard lost copies of the card, Moved when only
    ///          the other zone did, else Added.
    /// \param deck The deck (usually the working copy compared with HEAD).
    /// \return The changed entries of the deck with their change.
    public IReadOnlyDictionary<DeckCardEntry, EntryChange> ChangedEntriesIn(Deck deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        var before = Entries
            .GroupBy(entry => (entry.OracleId, entry.Zone))
            .ToDictionary(group => group.Key, group => group.Sum(entry => entry.Quantity));
        var after = deck.Entries
            .GroupBy(entry => (entry.OracleId, entry.Zone))
            .ToDictionary(group => group.Key, group => group.Sum(entry => entry.Quantity));
        int Gained(string oracleId, DeckZone zone) => after.GetValueOrDefault((oracleId, zone)) - before.GetValueOrDefault((oracleId, zone));

        EntryChange ChangeOf(string oracleId, DeckZone zone)
        {
            var gained = Gained(oracleId, zone);
            if (gained < 0)
            {
                return EntryChange.Removed;
            }

            if (zone == DeckZone.Mainboard)
            {
                return EntryChange.Added;
            }

            if (Gained(oracleId, DeckZone.Mainboard) < 0)
            {
                return EntryChange.Removed;
            }

            var otherZone = zone == DeckZone.Sideboard ? DeckZone.Considering : DeckZone.Sideboard;
            return Gained(oracleId, otherZone) < 0 ? EntryChange.Moved : EntryChange.Added;
        }

        return deck.Entries
            .Where(entry => entry.Zone != DeckZone.Commander)
            .Where(entry => Gained(entry.OracleId, entry.Zone) != 0)
            .ToDictionary(entry => entry, entry => ChangeOf(entry.OracleId, entry.Zone));
    }

    /// \brief Rebuilds deck entries from the snapshot.
    /// \return One new entry per snapshot entry.
    public IReadOnlyList<DeckCardEntry> ToEntries() => Entries.Select(entry => entry.ToEntry()).ToArray();
}
