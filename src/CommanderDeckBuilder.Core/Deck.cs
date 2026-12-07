namespace CommanderDeckBuilder.Core;

/// <summary>
/// Represents a Commander deck and owns its selected Commander information.
/// </summary>
public sealed class Deck
{
    private static readonly DeckValidationService Validation = new();
    private readonly List<DeckCardEntry> _entries = [];

    /// <summary>
    /// Gets whether the working state has real changes (cards, quantities, zones, printings, tags, Commanders) since the deck was created or last marked clean.
    /// </summary>
    public bool IsDirty { get; private set; }

    private Deck(DeckCommander primaryCommander, DeckCommander? secondaryCommander)
    {
        PrimaryCommander = primaryCommander;
        SecondaryCommander = secondaryCommander;
        EffectiveColorIdentity = EffectiveColorIdentityOf(primaryCommander, secondaryCommander);
    }

    /// <summary>
    /// Gets the required primary Commander selected for the deck.
    /// </summary>
    public DeckCommander PrimaryCommander { get; private set; }

    /// <summary>
    /// Gets the optional secondary Commander used by Partner, Background or Doctor's Companion mechanics.
    /// </summary>
    public DeckCommander? SecondaryCommander { get; private set; }

    /// <summary>
    /// Gets the combined color identity derived from all selected Commander slots.
    /// </summary>
    public ColorIdentity EffectiveColorIdentity { get; private set; }

    /// <summary>
    /// Gets the Commanders leading the deck: the primary, then the secondary when present.
    /// </summary>
    public IReadOnlyList<DeckCommander> Commanders =>
        SecondaryCommander is null ? [PrimaryCommander] : [PrimaryCommander, SecondaryCommander];

    /// <summary>
    /// Gets the card entries currently stored in the deck.
    /// </summary>
    public IReadOnlyCollection<DeckCardEntry> Entries => _entries.AsReadOnly();

    /// <summary>
    /// Creates a deck from the required primary Commander.
    /// </summary>
    /// <param name="primaryCommander">The primary Commander that defines the deck.</param>
    /// <param name="secondaryCommander">An optional valid secondary Commander slot.</param>
    /// <returns>A new deck with the selected primary Commander.</returns>
    public static Deck Create(
        DeckCommander? primaryCommander,
        DeckCommander? secondaryCommander = null)
    {
        ArgumentNullException.ThrowIfNull(primaryCommander);

        if (secondaryCommander is not null
            && secondaryCommander.Mechanic == DeckCommanderMechanic.Primary)
        {
            throw new ArgumentException(
                "A secondary Commander must use Partner, Background or Doctor's Companion.",
                nameof(secondaryCommander));
        }

        return new Deck(primaryCommander, secondaryCommander);
    }

    /// <summary>
    /// Rebuilds a stored deck as it was saved: its entries (validated again) and its pending-changes state.
    /// </summary>
    /// <param name="primaryCommander">The primary Commander.</param>
    /// <param name="secondaryCommander">The secondary Commander, if any.</param>
    /// <param name="entries">The stored entries, with quantities, zones and tags.</param>
    /// <param name="isDirty">Whether the deck had uncommitted changes when it was saved.</param>
    /// <returns>The restored deck.</returns>
    public static Deck Restore(
        DeckCommander primaryCommander,
        DeckCommander? secondaryCommander,
        IEnumerable<DeckCardEntry> entries,
        bool isDirty)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var deck = Create(primaryCommander, secondaryCommander);
        deck._entries.AddRange(entries);
        deck.Revalidate();
        deck.IsDirty = isDirty;
        return deck;
    }

    /// <summary>
    /// Replaces the primary Commander and derives the effective identity again.
    /// </summary>
    /// <param name="primaryCommander">The replacement primary Commander.</param>
    public void ChangePrimaryCommander(DeckCommander? primaryCommander)
    {
        ArgumentNullException.ThrowIfNull(primaryCommander);

        MarkDirtyIf(primaryCommander != PrimaryCommander);
        PrimaryCommander = primaryCommander;
        EffectiveColorIdentity = EffectiveColorIdentityOf(primaryCommander, SecondaryCommander);
        Revalidate();
    }

    /// <summary>
    /// Replaces or removes the secondary Commander and revalidates every card entry.
    /// </summary>
    /// <param name="secondaryCommander">The replacement secondary Commander, or null to remove it.</param>
    public void ChangeSecondaryCommander(DeckCommander? secondaryCommander)
    {
        if (secondaryCommander is not null
            && secondaryCommander.Mechanic == DeckCommanderMechanic.Primary)
        {
            throw new ArgumentException(
                "A secondary Commander must use Partner, Background or Doctor's Companion.",
                nameof(secondaryCommander));
        }

        MarkDirtyIf(secondaryCommander != SecondaryCommander);
        SecondaryCommander = secondaryCommander;
        EffectiveColorIdentity = EffectiveColorIdentityOf(PrimaryCommander, secondaryCommander);
        Revalidate();
    }

    /// <summary>
    /// Adds a card to a zone, incrementing the existing entry for the same printing in that zone.
    /// The same printing in another zone is a separate entry (copies still count across zones).
    /// </summary>
    public void AddCard(
        string oracleId,
        string selectedPrintingScryfallId,
        DeckZone zone,
        IEnumerable<string>? tags = null,
        OracleCard? oracleCard = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(oracleId);
        ArgumentException.ThrowIfNullOrWhiteSpace(selectedPrintingScryfallId);
        if (zone != DeckZone.Commander && IsCommanderCard(oracleId, oracleCard?.Name))
        {
            throw new InvalidOperationException(
                $"{oracleCard?.Name ?? CommanderEntry(oracleId)?.CardName} is the Commander: it cannot be added to the 99.");
        }

        if (zone == DeckZone.Commander)
        {
            if (CommanderEntry(oracleId) is { } commanderEntry)
            {
                throw new InvalidOperationException($"{commanderEntry.CardName} is the Commander: it stays in the Commander zone.");
            }

            if (!IsCommanderCard(oracleId, oracleCard?.Name))
            {
                throw new InvalidOperationException(OnlyCommandersMessage);
            }
        }

        var existingEntry = _entries.SingleOrDefault(entry =>
            entry.OracleId.Equals(oracleId, StringComparison.Ordinal)
            && entry.SelectedPrintingScryfallId.Equals(selectedPrintingScryfallId, StringComparison.Ordinal)
            && entry.Zone == zone);

        if (existingEntry is not null)
        {
            existingEntry.IncrementQuantity();
            if (oracleCard is not null)
            {
                existingEntry.AttachOracleCard(oracleCard);
            }

            existingEntry.AddTags(tags);
            MarkDirty();
            Revalidate();
            return;
        }

        _entries.Add(new DeckCardEntry(
            oracleId,
            selectedPrintingScryfallId,
            1,
            zone,
            tags,
            oracleCard));
        MarkDirty();
        Revalidate();
    }

    /// <summary>
    /// Increments the quantity of the entry for the selected printing.
    /// </summary>
    /// <param name="selectedPrintingScryfallId">The entry's printing.</param>
    /// <param name="zone">The entry's zone; needed only when the printing sits in more than one zone.</param>
    public void IncrementCard(string selectedPrintingScryfallId, DeckZone? zone = null) => AddCopies(selectedPrintingScryfallId, 1, zone);

    /// <summary>
    /// Adds several copies to the entry for the selected printing.
    /// </summary>
    /// <param name="selectedPrintingScryfallId">The entry's printing.</param>
    /// <param name="count">How many copies to add (at least one).</param>
    /// <param name="zone">The entry's zone; needed only when the printing sits in more than one zone.</param>
    public void AddCopies(string selectedPrintingScryfallId, int count, DeckZone? zone = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        var entry = GetNonCommanderEntry(selectedPrintingScryfallId, zone);
        for (var copy = 0; copy < count; copy++)
        {
            entry.IncrementQuantity();
        }

        MarkDirty();
        Revalidate();
    }

    /// <summary>
    /// Decrements the quantity of the entry for the selected printing.
    /// The entry is removed when its last copy is decremented.
    /// </summary>
    public void DecrementCard(string selectedPrintingScryfallId, DeckZone? zone = null)
    {
        var entry = GetNonCommanderEntry(selectedPrintingScryfallId, zone);
        if (!entry.DecrementQuantity())
        {
            _entries.Remove(entry);
        }
        MarkDirty();
        Revalidate();
    }

    /// <summary>
    /// Removes every copy represented by the entry for the selected printing.
    /// </summary>
    public void RemoveCard(string selectedPrintingScryfallId, DeckZone? zone = null)
    {
        _entries.Remove(GetNonCommanderEntry(selectedPrintingScryfallId, zone));
        MarkDirty();
        Revalidate();
    }

    /// <summary>
    /// Moves an entry to another deck zone without changing its card data;
    /// when the destination already holds the same printing the two entries merge.
    /// </summary>
    /// <param name="selectedPrintingScryfallId">The entry's printing.</param>
    /// <param name="destination">The zone to move to.</param>
    /// <param name="zone">The entry's current zone; needed only when the printing sits in more than one zone.</param>
    public void MoveCard(string selectedPrintingScryfallId, DeckZone destination, DeckZone? zone = null)
    {
        var entry = GetNonCommanderEntry(selectedPrintingScryfallId, zone);
        if (destination == DeckZone.Commander)
        {
            throw new InvalidOperationException(OnlyCommandersMessage);
        }

        if (entry.Zone == destination)
        {
            return;
        }

        if (FindEntry(selectedPrintingScryfallId, destination) is { } target)
        {
            target.MergeFrom(entry);
            _entries.Remove(entry);
        }
        else
        {
            entry.MoveTo(destination);
        }

        MarkDirty();
        Revalidate();
    }

    /// <summary>
    /// Changes the selected printing for an existing entry.
    /// </summary>
    /// <param name="currentPrintingScryfallId">The entry's printing.</param>
    /// <param name="selectedPrintingScryfallId">The printing to switch to; an entry already using it in the same zone absorbs this one.</param>
    /// <param name="zone">The entry's zone; needed only when the printing sits in more than one zone.</param>
    public void ChangePrinting(
        string currentPrintingScryfallId,
        string selectedPrintingScryfallId,
        DeckZone? zone = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(selectedPrintingScryfallId);

        var source = GetEntry(currentPrintingScryfallId, zone);
        var target = _entries.SingleOrDefault(entry =>
            !ReferenceEquals(entry, source)
            && entry.Zone == source.Zone
            && entry.SelectedPrintingScryfallId.Equals(
                selectedPrintingScryfallId,
                StringComparison.Ordinal));

        if (target is not null)
        {
            if (!target.OracleId.Equals(source.OracleId, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "A printing identifier cannot be reassigned to a different Oracle card.");
            }

            target.MergeFrom(source);
            _entries.Remove(source);
            MarkDirty();
            Revalidate();
            return;
        }

        MarkDirtyIf(!source.SelectedPrintingScryfallId.Equals(selectedPrintingScryfallId, StringComparison.Ordinal));
        source.ChangePrinting(selectedPrintingScryfallId);
        Revalidate();
    }

    /// <summary>
    /// Adds a custom tag to an existing entry.
    /// </summary>
    public void AddTag(string selectedPrintingScryfallId, string tag, DeckZone? zone = null) =>
        MarkDirtyIf(GetEntry(selectedPrintingScryfallId, zone).AddTag(tag));

    /// <summary>
    /// Removes a custom tag from an existing entry.
    /// </summary>
    public void RemoveTag(string selectedPrintingScryfallId, string tag, DeckZone? zone = null) =>
        MarkDirtyIf(GetEntry(selectedPrintingScryfallId, zone).RemoveTag(tag));

    /// <summary>
    /// Replaces every entry with a stored state (a commit being restored); the deck is dirty only if something differs.
    /// </summary>
    /// <param name="entries">The entries of the restored state.</param>
    public void ReplaceEntries(IEnumerable<DeckCardEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        Replace(_ => true, entries);
    }

    /// <summary>
    /// Replaces every entry of one card (all its printings and zones) with a stored state; no entry removes the card.
    /// </summary>
    /// <param name="oracleId">The card to restore.</param>
    /// <param name="entries">The card's entries in the restored state (empty when the card was absent).</param>
    public void ReplaceCard(string oracleId, IEnumerable<DeckCardEntry> entries)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(oracleId);
        ArgumentNullException.ThrowIfNull(entries);
        var restored = entries.ToArray();
        if (restored.Any(entry => entry.OracleId != oracleId))
        {
            throw new ArgumentException("Every restored entry must be the card being restored.", nameof(entries));
        }

        Replace(entry => entry.OracleId == oracleId, restored);
    }

    private void Replace(Predicate<DeckCardEntry> replaced, IEnumerable<DeckCardEntry> entries)
    {
        var before = DeckSnapshot.Of(this);
        _entries.RemoveAll(replaced);
        _entries.AddRange(entries);
        Revalidate();
        MarkDirtyIf(!before.HasSameEntriesAs(DeckSnapshot.Of(this)));
    }

    /// <summary>
    /// Marks the current deck working state as clean after saving or committing.
    /// </summary>
    public void MarkAsClean()
    {
        IsDirty = false;
    }

    /// <summary>
    /// Records a real change of the working state.
    /// </summary>
    private void MarkDirty() => IsDirty = true;

    /// <summary>
    /// Records a change only when the operation really changed the working state; no-ops leave the flag untouched.
    /// </summary>
    private void MarkDirtyIf(bool changed)
    {
        if (changed)
        {
            MarkDirty();
        }
    }

    /// <summary>
    /// Restores the validity invariant: every entry's violation flags reflect the current deck state.
    /// Every mutator that can change validity calls this as its last step.
    /// </summary>
    private void Revalidate()
    {
        foreach (var result in Validation.Evaluate(this))
        {
            result.Entry.ApplyValidation(result.HasColorIdentityViolation, result.HasCopyLimitViolation);
        }
    }

    /// <summary>
    /// Determines whether a card is one of the deck's Commanders (its Commander-zone card, or a Commander's name).
    /// </summary>
    /// <param name="oracleId">The card's oracle identifier.</param>
    /// <param name="name">The card's name, when known.</param>
    /// <returns><see langword="true"/> when the card leads the deck and so cannot be part of the 99.</returns>
    public bool IsCommanderCard(string oracleId, string? name) =>
        CommanderEntry(oracleId) is not null
        || (name is not null && Commanders.Any(commander => commander.Name.Equals(name, StringComparison.Ordinal)));

    private const string OnlyCommandersMessage = "Only the deck's Commanders go in the Commander zone.";

    private DeckCardEntry? CommanderEntry(string oracleId) =>
        _entries.FirstOrDefault(entry =>
            entry.Zone == DeckZone.Commander && entry.OracleId.Equals(oracleId, StringComparison.Ordinal));

    /// <summary>
    /// Gets an entry whose quantity or zone may change: the Commander card stays in its zone with one copy.
    /// </summary>
    private DeckCardEntry GetNonCommanderEntry(string selectedPrintingScryfallId, DeckZone? zone)
    {
        var entry = GetEntry(selectedPrintingScryfallId, zone);
        return entry.Zone == DeckZone.Commander
            ? throw new InvalidOperationException($"{entry.CardName} is the Commander: it stays in the Commander zone.")
            : entry;
    }

    /// <summary>
    /// Finds the entry of a printing; the zone picks one when the printing sits in several zones.
    /// </summary>
    private DeckCardEntry GetEntry(string selectedPrintingScryfallId, DeckZone? zone)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(selectedPrintingScryfallId);

        var matches = _entries.Where(entry =>
            entry.SelectedPrintingScryfallId.Equals(selectedPrintingScryfallId, StringComparison.Ordinal)
            && (zone is null || entry.Zone == zone)).ToArray();
        return matches.Length switch
        {
            1 => matches[0],
            0 => throw new InvalidOperationException($"No deck card entry uses printing '{selectedPrintingScryfallId}'."),
            _ => throw new InvalidOperationException($"{matches[0].CardName} uses this printing in more than one zone: say which zone."),
        };
    }

    private DeckCardEntry? FindEntry(string selectedPrintingScryfallId, DeckZone zone) =>
        _entries.SingleOrDefault(entry =>
            entry.SelectedPrintingScryfallId.Equals(selectedPrintingScryfallId, StringComparison.Ordinal)
            && entry.Zone == zone);

    /// <summary>
    /// Determines whether Commander and Mainboard entries total exactly 100 cards.
    /// </summary>
    /// <param name="entries">The card entries to count.</param>
    /// <returns><see langword="true"/> when the complete deck contains exactly 100 cards.</returns>
    public static bool IsDeckSizeValid(IEnumerable<DeckCardEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var count = entries
            .Where(entry => entry.Zone is DeckZone.Commander or DeckZone.Mainboard)
            .Sum(entry => entry.Quantity);

        return count == 100;
    }

    /// <summary>
    /// The effective color identity of a deck: the union of its Commanders' identities.
    /// </summary>
    /// <param name="primaryCommander">The primary Commander.</param>
    /// <param name="secondaryCommander">The secondary Commander, if any.</param>
    /// <returns>The identity every card of the deck must fit in.</returns>
    public static ColorIdentity EffectiveColorIdentityOf(
        DeckCommander primaryCommander,
        DeckCommander? secondaryCommander)
    {
        ArgumentNullException.ThrowIfNull(primaryCommander);

        return secondaryCommander is null
            ? primaryCommander.Identity
            : ColorIdentity.Union(primaryCommander.Identity, secondaryCommander.Identity);
    }
}

/// <summary>
/// Identifies a Commander selected for a deck.
/// </summary>
/// <param name="Name">The display name of the selected Commander.</param>
/// <param name="Identity">The color identity derived from the selected Commander.</param>
/// <param name="Mechanic">The Commander pairing mechanic represented by this slot.</param>
public sealed record DeckCommander(
    string Name,
    ColorIdentity Identity,
    DeckCommanderMechanic Mechanic = DeckCommanderMechanic.Primary);
