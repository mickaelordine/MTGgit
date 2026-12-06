namespace CommanderDeckBuilder.Core;

/// \brief Writes a deck as Moxfield text (sections, printings, #tags) or as plain text (`1 Sol Ring`) (#7).
public sealed class DeckExportService
{
    private static readonly (DeckZone Zone, string Header)[] Sections =
    [
        (DeckZone.Commander, "COMMANDER:"),
        (DeckZone.Mainboard, "DECK:"),
        (DeckZone.Sideboard, "SIDEBOARD:"),
        (DeckZone.Considering, "CONSIDERING:"),
    ];

    private readonly IPrintingService _printings;

    /// \brief Creates the service.
    /// \param printings Finds the set code and collector number of each entry's printing.
    public DeckExportService(IPrintingService printings)
    {
        ArgumentNullException.ThrowIfNull(printings);
        _printings = printings;
    }

    /// \brief Writes the Moxfield text: one section per non-empty zone, one line per printing,
    ///        `qty Name (SET) number #tags`; a printing the catalog does not know is written by name only.
    /// \param deck The deck.
    /// \return The text, ready to paste into Moxfield (and to import back here).
    public async Task<string> ToMoxfieldAsync(Deck deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        var blocks = new List<string>();
        foreach (var (zone, header) in Sections)
        {
            var lines = new List<string> { header };
            foreach (var entry in InDisplayOrder(deck, zone))
            {
                lines.Add(await MoxfieldLineAsync(entry));
            }

            if (zone == DeckZone.Commander)
            {
                // A Commander whose printing was unknown at creation has no Commander-zone entry: write it by name.
                lines.AddRange(deck.Commanders
                    .Where(commander => !deck.Entries.Any(entry => entry.Zone == DeckZone.Commander && entry.CardName == commander.Name))
                    .Select(commander => $"1 {commander.Name}"));
            }

            if (lines.Count > 1)
            {
                blocks.Add(string.Join(Environment.NewLine, lines));
            }
        }

        return string.Join(Environment.NewLine + Environment.NewLine, blocks);
    }

    /// \brief Writes the plain text: the Commanders, then the Mainboard by name with the copies of every printing summed.
    ///        Sideboard, Considering and tags have no place in plain text and are left out.
    /// \param deck The deck.
    /// \return The text.
    public string ToPlainText(Deck deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        var commanders = deck.Commanders.Select(commander => $"1 {commander.Name}");
        var mainboard = deck.Entries
            .Where(entry => entry.Zone == DeckZone.Mainboard)
            .GroupBy(entry => entry.CardName, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => $"{group.Sum(entry => entry.Quantity)} {group.Key}");
        return string.Join(Environment.NewLine, commanders.Concat(mainboard));
    }

    /// \brief The Commanders keep the deck order (primary first); the other zones are sorted by name.
    private static IEnumerable<DeckCardEntry> InDisplayOrder(Deck deck, DeckZone zone)
    {
        var entries = deck.Entries.Where(entry => entry.Zone == zone);
        return zone == DeckZone.Commander ? entries : entries.OrderBy(entry => entry.CardName, StringComparer.OrdinalIgnoreCase);
    }

    private async Task<string> MoxfieldLineAsync(DeckCardEntry entry)
    {
        var line = $"{entry.Quantity} {entry.CardName}";
        if (await PrintingOfAsync(entry) is { } printing)
        {
            line += $" ({printing.SetCode.ToUpperInvariant()}) {printing.CollectorNumber}";
        }

        // Tags never contain spaces (Tag normalization removes them), as the Moxfield grammar requires.
        foreach (var tag in entry.Tags.Order(StringComparer.Ordinal))
        {
            line += " " + tag;
        }

        return line;
    }

    private async Task<CardPrinting?> PrintingOfAsync(DeckCardEntry entry)
    {
        if (!Guid.TryParse(entry.OracleId, out var oracleId) || !Guid.TryParse(entry.SelectedPrintingScryfallId, out var printingId))
        {
            return null;
        }

        var printings = await _printings.GetPrintingsForCardAsync(oracleId);
        return printings.FirstOrDefault(printing => printing.ScryfallId == printingId);
    }
}
