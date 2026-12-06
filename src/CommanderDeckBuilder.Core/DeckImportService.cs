namespace CommanderDeckBuilder.Core;

/// \brief The outcome of an import: the deck (null when no valid Commander was found) and what was skipped.
/// \param Deck The imported deck, clean, or null.
/// \param Problems The skipped lines and why, ordered by line.
public sealed record DeckImportResult(Deck? Deck, IReadOnlyList<DeckListProblem> Problems);

/// \brief Builds a deck from a pasted plain-text or Moxfield list (#7).
/// \details Each line resolves by (SET) collector number first, then by exact name in its latest printing.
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
        var problems = new List<DeckListProblem>(parsed.Problems);
        var cards = new Dictionary<DeckListLine, CatalogCard>();
        foreach (var line in parsed.Lines)
        {
            if (await ResolveAsync(line, cancellationToken) is { } card)
            {
                cards[line] = card;
            }
            else
            {
                problems.Add(Problem(line, $"Unknown card: {line.Name}."));
            }
        }

        var deck = BuildDeck(parsed.Lines, cards, problems);
        return new DeckImportResult(deck, problems.OrderBy(problem => problem.LineNumber).ToArray());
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

    private static void Add(Deck deck, DeckListLine line, CatalogCard card, DeckZone zone, List<DeckListProblem> problems)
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
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            problems.Add(Problem(line, exception.Message));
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
