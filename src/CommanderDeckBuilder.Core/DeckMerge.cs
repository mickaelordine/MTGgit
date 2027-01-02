namespace CommanderDeckBuilder.Core;

/// \brief A card changed in different ways on the two branches being merged: someone has to choose.
/// \param OracleId The card.
/// \param CardName The card name.
/// \param Ours Its entries on the current branch (empty: not in the deck).
/// \param Theirs Its entries on the branch being merged (empty: not in the deck).
public sealed record MergeConflict(string OracleId, string CardName, IReadOnlyList<SnapshotEntry> Ours, IReadOnlyList<SnapshotEntry> Theirs);

/// \brief A three-way merge of deck states, card by card.
/// \details A card changed on one branch only takes that change; a card changed the same way on both is settled; any
///          other card is a conflict. What counts as a change is what the diff reports (so not the printings).
public sealed class DeckMerge
{
    private readonly DeckSnapshot _ours;
    private readonly DeckSnapshot _theirs;
    private readonly HashSet<string> _fromTheirs;

    private DeckMerge(DeckSnapshot ours, DeckSnapshot theirs, HashSet<string> fromTheirs, IReadOnlyList<MergeConflict> conflicts)
    {
        _ours = ours;
        _theirs = theirs;
        _fromTheirs = fromTheirs;
        Conflicts = conflicts;
    }

    /// \brief Gets the cards to choose, by name.
    public IReadOnlyList<MergeConflict> Conflicts { get; }

    /// \brief Compares both branches with their common ancestor.
    /// \param ancestor The last state both branches share.
    /// \param ours The current branch.
    /// \param theirs The branch being merged.
    /// \param diff Tells whether a card changed.
    /// \return The merge, with its conflicts to choose.
    public static DeckMerge Plan(DeckSnapshot ancestor, DeckSnapshot ours, DeckSnapshot theirs, IDeckDiffService diff)
    {
        ArgumentNullException.ThrowIfNull(ancestor);
        ArgumentNullException.ThrowIfNull(ours);
        ArgumentNullException.ThrowIfNull(theirs);
        ArgumentNullException.ThrowIfNull(diff);
        var fromTheirs = new HashSet<string>(StringComparer.Ordinal);
        var conflicts = new List<MergeConflict>();
        foreach (var card in ancestor.Entries.Concat(ours.Entries).Concat(theirs.Entries).GroupBy(entry => entry.OracleId, StringComparer.Ordinal))
        {
            if (diff.IsSameCard(ancestor, theirs, card.Key) || diff.IsSameCard(ours, theirs, card.Key))
            {
                continue;
            }

            if (diff.IsSameCard(ancestor, ours, card.Key))
            {
                fromTheirs.Add(card.Key);
            }
            else
            {
                conflicts.Add(new MergeConflict(card.Key, card.First().CardName, ours.EntriesOf(card.Key), theirs.EntriesOf(card.Key)));
            }
        }

        return new DeckMerge(ours, theirs, fromTheirs, conflicts.OrderBy(conflict => conflict.CardName, StringComparer.OrdinalIgnoreCase).ToArray());
    }

    /// \brief Builds the merged state.
    /// \param takeTheirs The conflicting cards to take from the branch being merged; the others stay as they are.
    /// \return The merged state.
    public DeckSnapshot Resolve(IEnumerable<string> takeTheirs)
    {
        ArgumentNullException.ThrowIfNull(takeTheirs);
        var theirs = _fromTheirs.Concat(takeTheirs.Intersect(Conflicts.Select(conflict => conflict.OracleId), StringComparer.Ordinal))
            .ToHashSet(StringComparer.Ordinal);
        return DeckSnapshot.FromEntries(_ours.Entries.Where(entry => !theirs.Contains(entry.OracleId))
            .Concat(_theirs.Entries.Where(entry => theirs.Contains(entry.OracleId))));
    }
}
