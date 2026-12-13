namespace CommanderDeckBuilder.Core;

/// \brief The outcome of an import: the deck (null when no valid Commander was found) and what was skipped.
/// \param Deck The imported deck, clean, or null.
/// \param Problems The skipped lines and why, ordered by line.
public sealed record DeckImportResult(Deck? Deck, IReadOnlyList<DeckListProblem> Problems);

/// \brief A deck list whose lines were looked up in the catalog.
/// \param Cards The lines found in the catalog, in list order, with their card and printing.
/// \param Problems The lines that could not be read or found.
public sealed record DeckListResolution(IReadOnlyList<ResolvedDeckListLine> Cards, IReadOnlyList<DeckListProblem> Problems);

/// \brief One line of a deck list and the catalog card it names.
/// \param Line The parsed line.
/// \param Card The card and printing it resolves to.
public sealed record ResolvedDeckListLine(DeckListLine Line, CatalogCard Card);

/// \brief The outcome of a bulk add into one zone.
/// \param CardsAdded How many copies were added.
/// \param Problems The skipped lines and why, ordered by line.
public sealed record DeckBulkAddResult(int CardsAdded, IReadOnlyList<DeckListProblem> Problems);

/// \brief Builds a deck from a pasted plain-text or Moxfield list (#7).
/// \details Each line resolves by (SET) collector number first, then by exact name in its cheapest printing.
///          The Commander is the "Commander:" section, or else the first line (and the second when it pairs).
///          Bad lines are reported, never thrown; the deck's own rules (Commander zone, red dot) apply as usual.
public sealed class DeckImportService
{
    private const int MaxCommanders = 2;
    private readonly IDeckCardCatalog _catalog;

    /// \brief Creates the service.
    /// \param catalog The local card catalog.
    public DeckImportService(IDeckCardCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _catalog = catalog;
    }

    /// \brief Imports a deck list.
    /// \param text The pasted text.
    /// \param cancellationToken Cancels the catalog lookups.
    /// \return The deck and the problem summary.
    public async Task<DeckImportResult> ImportAsync(string text, CancellationToken cancellationToken = default)
    {
        var parsed = DeckListParser.Parse(text);
        var resolution = await ResolveAsync(parsed, cancellationToken);
        var problems = new List<DeckListProblem>(resolution.Problems);
        var cards = resolution.Cards.ToDictionary(resolved => resolved.Line, resolved => resolved.Card);
        var deck = BuildDeck(parsed.Lines, cards, problems);
        return new DeckImportResult(deck, problems.OrderBy(problem => problem.LineNumber).ToArray());
    }

    /// \brief Reads a pasted list and looks every line up in the catalog (nothing is added yet).
    /// \param text The pasted text.
    /// \param cancellationToken Cancels the catalog lookups.
    /// \return The cards found and the lines skipped.
    public Task<DeckListResolution> ResolveAsync(string text, CancellationToken cancellationToken = default) =>
        ResolveAsync(DeckListParser.Parse(text), cancellationToken);

    /// \brief Looks some already parsed lines up in the catalog (nothing is added yet).
    /// \param lines The lines.
    /// \param cancellationToken Cancels the catalog lookups.
    /// \return The cards found and the lines not found.
    public Task<DeckListResolution> ResolveAsync(IReadOnlyList<DeckListLine> lines, CancellationToken cancellationToken = default) =>
        ResolveAsync(new ParsedDeckList(lines, []), cancellationToken);

    /// \brief Bulk add: puts every resolved line into one zone of an existing deck, whatever section it was written under.
    /// \details A card already in the zone gets the copies added; a line the deck refuses (e.g. its Commander) is reported.
    /// \param deck The deck to fill.
    /// \param resolution The resolved list.
    /// \param zone The zone to fill (Mainboard, Sideboard or Considering).
    /// \return How many copies were added and the skipped lines.
    /// \exception ArgumentException The zone is the Commander zone.
    public static DeckBulkAddResult AddTo(Deck deck, DeckListResolution resolution, DeckZone zone)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(resolution);
        if (zone == DeckZone.Commander)
        {
            throw new ArgumentException("Cards are bulk added to the Mainboard, the Sideboard or Considering.", nameof(zone));
        }

        var problems = new List<DeckListProblem>(resolution.Problems);
        var added = resolution.Cards
            .Where(resolved => Add(deck, resolved.Line, resolved.Card, zone, problems))
            .Sum(resolved => resolved.Line.Quantity);
        return new DeckBulkAddResult(added, problems.OrderBy(problem => problem.LineNumber).ToArray());
    }

    private async Task<DeckListResolution> ResolveAsync(ParsedDeckList parsed, CancellationToken cancellationToken)
    {
        var problems = new List<DeckListProblem>(parsed.Problems);
        var cards = new List<ResolvedDeckListLine>();
        foreach (var line in parsed.Lines)
        {
            if (await ResolveAsync(line, cancellationToken) is { } card)
            {
                cards.Add(new ResolvedDeckListLine(line, card));
            }
            else
            {
                problems.Add(Problem(line, $"Unknown card: {line.Name}."));
            }
        }

        return new DeckListResolution(cards, problems);
    }

    private static Deck? BuildDeck(IReadOnlyList<DeckListLine> lines, IReadOnlyDictionary<DeckListLine, CatalogCard> cards, List<DeckListProblem> problems)
    {
        var commanderLines = CommanderLines(lines, cards, problems);
        if (commanderLines.Count == 0)
        {
            problems.Add(new DeckListProblem(0, string.Empty, "No Commander: write it on the first line or under \"Commander:\"."));
            return null;
        }

        if (!cards.TryGetValue(commanderLines[0], out var primary))
        {
            return null; // already reported as unknown
        }

        if (!primary.Card.IsPossibleCommander)
        {
            problems.Add(Problem(commanderLines[0], $"{primary.Card.Name} cannot be a Commander."));
            return null;
        }

        CatalogCard? secondary = null;
        if (commanderLines.Count > 1 && cards.TryGetValue(commanderLines[1], out var second))
        {
            if (!CanLeadTogether(primary.Card, second.Card))
            {
                problems.Add(Problem(commanderLines[1], $"{second.Card.Name} cannot pair with {primary.Card.Name}."));
            }
            else
            {
                secondary = second;
            }
        }

        var deck = CommanderPairing.CreateDeck(primary.Card, secondary?.Card);
        Add(deck, commanderLines[0], primary, DeckZone.Commander, problems);
        if (secondary is not null)
        {
            Add(deck, commanderLines[1], secondary, DeckZone.Commander, problems);
        }

        foreach (var line in lines.Where(line => !commanderLines.Contains(line) && line.Section != DeckListSection.Commander))
        {
            if (cards.TryGetValue(line, out var card))
            {
                Add(deck, line, card, ZoneOf(line.Section), problems);
            }
        }

        deck.MarkAsClean();
        return deck;
    }

    /// \brief The "Commander:" lines, or else the first line plus the second one when it pairs with it.
    private static List<DeckListLine> CommanderLines(
        IReadOnlyList<DeckListLine> lines,
        IReadOnlyDictionary<DeckListLine, CatalogCard> cards,
        List<DeckListProblem> problems)
    {
        var section = lines.Where(line => line.Section == DeckListSection.Commander).ToList();
        if (section.Count > 0)
        {
            foreach (var extra in section.Skip(MaxCommanders))
            {
                problems.Add(Problem(extra, $"A deck has at most two Commanders: {extra.Name} was skipped."));
            }

            return section.Take(MaxCommanders).ToList();
        }

        var unspecified = lines.Where(line => line.Section == DeckListSection.Unspecified).Take(MaxCommanders).ToList();
        if (unspecified.Count == MaxCommanders
            && !(cards.TryGetValue(unspecified[0], out var first)
                 && cards.TryGetValue(unspecified[1], out var second)
                 && CanLeadTogether(first.Card, second.Card)))
        {
            unspecified.RemoveAt(1);
        }

        return unspecified;
    }

    /// \brief Whether two cards can lead a deck together (the first is a Commander and the second pairs with it).
    private static bool CanLeadTogether(CardSearchResult first, CardSearchResult second) =>
        first.IsPossibleCommander && CommanderPairing.SecondaryMechanic(first, second) is not null;

    /// \return True when the line's copies were added.
    private static bool Add(Deck deck, DeckListLine line, CatalogCard card, DeckZone zone, List<DeckListProblem> problems)
    {
        var printingId = card.Printing.ScryfallId.ToString("D");
        var oracleCard = OracleCard.From(card.Card);
        try
        {
            deck.AddCard(card.Card.OracleId, printingId, zone, line.Tags, oracleCard);
            if (zone != DeckZone.Commander && line.Quantity > 1)
            {
                deck.AddCopies(printingId, line.Quantity - 1, zone);
            }

            return true;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            problems.Add(Problem(line, exception.Message));
            return false;
        }
    }

    private async Task<CatalogCard?> ResolveAsync(DeckListLine line, CancellationToken cancellationToken)
    {
        if (line.SetCode is not null && line.CollectorNumber is not null
            && await _catalog.FindPrintingAsync(line.SetCode, line.CollectorNumber, cancellationToken) is { } printed
            && CardNameNormalizer.Names(printed.Card.Name, line.Name))
        {
            return printed;
        }

        return await _catalog.FindByNameAsync(line.Name, cancellationToken);
    }

    private static DeckZone ZoneOf(DeckListSection section) => section switch
    {
        DeckListSection.Sideboard => DeckZone.Sideboard,
        DeckListSection.Considering => DeckZone.Considering,
        _ => DeckZone.Mainboard,
    };

    private static DeckListProblem Problem(DeckListLine line, string message) => new(line.LineNumber, line.Name, message);
}
