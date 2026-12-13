namespace CommanderDeckBuilder.Core;

/// \brief The outcome of a bulk edit.
/// \param CardsAdded How many copies came into the zone (0 when there were problems).
/// \param CardsRemoved How many copies left the zone (0 when there were problems).
/// \param Problems The lines that stopped the edit; when there is any, nothing was changed.
public sealed record DeckBulkEditResult(int CardsAdded, int CardsRemoved, IReadOnlyList<DeckListProblem> Problems);

/// \brief An edited zone text, read: its lines, and the catalog cards of the lines that name no card of the zone.
/// \param Zone The zone edited.
/// \param Lines The card lines.
/// \param NewCards The lines naming a card not in the zone, found in the catalog.
/// \param Problems The malformed lines and the lines found nowhere.
public sealed record DeckZoneTextEdit(
    DeckZone Zone, IReadOnlyList<DeckListLine> Lines, IReadOnlyList<ResolvedDeckListLine> NewCards, IReadOnlyList<DeckListProblem> Problems);

/// \brief Bulk edit: one zone of a deck written as plain text. Deleted lines and lowered quantities remove cards; new
/// lines and raised quantities add them (a card written again gets one more copy).
public static class DeckZoneText
{
    /// \brief Writes a zone one line per card (`7 Mountain`), the copies of every printing summed, sorted by name.
    /// \param deck The deck.
    /// \param zone The zone (Mainboard, Sideboard or Considering).
    /// \return The text.
    /// \exception ArgumentException The zone is the Commander zone.
    public static string Write(Deck deck, DeckZone zone)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ThrowIfCommanderZone(zone);
        return string.Join(Environment.NewLine, CardsIn(deck, zone)
            .OrderBy(card => card.Key, StringComparer.OrdinalIgnoreCase)
            .Select(card => $"{card.Sum(entry => entry.Quantity)} {card.Key}"));
    }

    /// \brief Reads an edited zone text: a line naming a card of the zone needs no lookup (it may have left the
    ///        catalog), the others are looked up in the catalog (cheapest printing, or the written set and number).
    /// \param deck The deck.
    /// \param zone The zone (Mainboard, Sideboard or Considering).
    /// \param text The edited text.
    /// \param importer Looks the new cards up.
    /// \param cancellationToken Cancels the lookups.
    /// \return The read edit, to apply with Apply.
    /// \exception ArgumentException The zone is the Commander zone.
    public static async Task<DeckZoneTextEdit> ReadAsync(Deck deck, DeckZone zone, string text, DeckImportService importer, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(importer);
        ThrowIfCommanderZone(zone);
        var parsed = DeckListParser.Parse(text);
        var names = CardsIn(deck, zone).Select(card => card.Key).ToArray();
        var others = parsed.Lines.Where(line => !names.Any(name => CardNameNormalizer.Names(name, line.Name))).ToArray();
        var resolution = await importer.ResolveAsync(others, cancellationToken);
        return new DeckZoneTextEdit(zone, parsed.Lines, resolution.Cards, parsed.Problems.Concat(resolution.Problems).ToArray());
    }

    /// \brief Applies a read edit: every card of the zone ends with the copies its lines add up to.
    /// \details Copies are taken off the last printing added first and added to it; a new card comes in the printing
    ///          found by ReadAsync, with the line's tags. Any problem (malformed line, unknown card, the Commander
    ///          written in the zone) is reported and nothing changes, so a typo never deletes the card it misspells.
    /// \param deck The deck to edit.
    /// \param zone The zone the edit was read for.
    /// \param edit The read edit.
    /// \return How many copies were added and removed, and the problems.
    public static DeckBulkEditResult Apply(Deck deck, DeckZone zone, DeckZoneTextEdit edit)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(edit);
        ThrowIfCommanderZone(zone);
        if (edit.Zone != zone)
        {
            throw new ArgumentException("The edit was read for another zone.", nameof(edit));
        }

        var problems = new List<DeckListProblem>(edit.Problems);
        var cards = CardsIn(deck, zone).ToArray();
        var wanted = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var line in edit.Lines)
        {
            if (cards.FirstOrDefault(card => CardNameNormalizer.Names(card.Key, line.Name)) is { } card)
            {
                wanted[card.Key] = wanted.GetValueOrDefault(card.Key) + line.Quantity;
            }
        }

        foreach (var resolved in edit.NewCards.Where(resolved => deck.IsCommanderCard(resolved.Card.Card.OracleId, resolved.Card.Card.Name)))
        {
            problems.Add(Problem(resolved.Line, $"{resolved.Card.Card.Name} is the Commander: it cannot be added to the 99."));
        }

        if (problems.Count > 0)
        {
            return new DeckBulkEditResult(0, 0, problems.OrderBy(problem => problem.LineNumber).ToArray());
        }

        var added = 0;
        var removed = 0;
        foreach (var card in cards)
        {
            var difference = wanted.GetValueOrDefault(card.Key) - card.Sum(entry => entry.Quantity);
            if (difference < 0)
            {
                removed += Remove(deck, zone, card, -difference);
            }
            else if (difference > 0)
            {
                deck.AddCopies(card.Last().SelectedPrintingScryfallId, difference, zone);
                added += difference;
            }
        }

        var newCards = DeckImportService.AddTo(deck, new DeckListResolution(edit.NewCards, []), zone);
        return new DeckBulkEditResult(added + newCards.CardsAdded, removed, newCards.Problems);
    }

    /// \brief Takes copies off the card's entries, the last added first; returns how many were taken.
    private static int Remove(Deck deck, DeckZone zone, IEnumerable<DeckCardEntry> entries, int copies)
    {
        var removed = 0;
        foreach (var entry in entries.Reverse())
        {
            if (removed == copies)
            {
                break;
            }

            if (entry.Quantity <= copies - removed)
            {
                removed += entry.Quantity;
                deck.RemoveCard(entry.SelectedPrintingScryfallId, zone);
                continue;
            }

            while (removed < copies)
            {
                deck.DecrementCard(entry.SelectedPrintingScryfallId, zone);
                removed++;
            }
        }

        return removed;
    }

    /// \brief The entries of the zone grouped by card name, in deck order.
    private static IEnumerable<IGrouping<string, DeckCardEntry>> CardsIn(Deck deck, DeckZone zone) =>
        deck.Entries.Where(entry => entry.Zone == zone).GroupBy(entry => entry.CardName, StringComparer.Ordinal);

    private static DeckListProblem Problem(DeckListLine line, string message) =>
        new(line.LineNumber, $"{line.Quantity} {line.Name}", message);

    private static void ThrowIfCommanderZone(DeckZone zone)
    {
        if (zone == DeckZone.Commander)
        {
            throw new ArgumentException("Bulk edit works on the Mainboard, the Sideboard or Considering.", nameof(zone));
        }
    }
}
