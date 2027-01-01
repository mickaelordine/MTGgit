namespace CommanderDeckBuilder.Core;

/// \brief Suggests cards for a deck with ScryLens, the open-source model of Alessandro Grassi ("Herz").
public interface IScryLensService
{
    /// \brief Finds the cards the model would add to a deck.
    /// \param request The deck, and the card they must be similar to, if any.
    /// \param cancellationToken Cancels the wait.
    /// \return The cards, best first, or null when the card they must be similar to is unknown. The score is relative to
    ///         the best card (1); the effects are what each card does.
    Task<IReadOnlyList<SimilarCard>?> RecommendAsync(ScryLensRequest request, CancellationToken cancellationToken = default);

    /// \brief Analyzes a deck: bracket, roles, gaps, combos. The request's search is not used.
    /// \param request The deck.
    /// \param cancellationToken Cancels the wait.
    Task<DeckAnalysis> AnalyzeAsync(ScryLensRequest request, CancellationToken cancellationToken = default);

    /// \brief Finds Scryfall's community tags by name or description, the names that start with the text first.
    /// \param text What is typed.
    /// \param limit How many tags are returned at most.
    /// \param cancellationToken Cancels the wait.
    Task<IReadOnlyList<ScryLensTag>> FindTagsAsync(string text, int limit, CancellationToken cancellationToken = default);
}

/// \brief A community tag of Scryfall that can be searched.
/// \param Slug The name ("draw-engine").
/// \param CardCount How many cards have it.
/// \param Description What it means; often empty.
public sealed record ScryLensTag(string Slug, int CardCount, string Description);

/// \brief The deck ScryLens looks at.
/// \param Commanders The names of the Commanders.
/// \param Mainboard The names and copies of the Mainboard cards.
/// \param CommanderIdentity The deck's color identity: only cards within it are found.
public sealed record ScryLensRequest(
    IReadOnlyList<string> Commanders,
    IReadOnlyList<(string Name, int Quantity)> Mainboard,
    ColorIdentity CommanderIdentity)
{
    /// \brief Gets the card the found ones must be similar to, or null for the best cards for the whole deck.
    public string? SimilarToOracleId { get; init; }

    /// \brief Gets what is looked for; by default the best cards for the deck.
    public ScryLensSearch Search { get; init; } = new();

    /// \brief Gets the cards never to suggest.
    public IReadOnlyCollection<string> ExcludedOracleIds { get; init; } = [];

    /// \brief Gets how many cards are returned at most.
    public int Limit { get; init; } = 60;

    /// \brief Describes a deck: the cards of every zone are excluded, Sideboard and Considering are not part of the deck.
    /// \param deck The deck.
    /// \param identity The color identity of its Commanders.
    public static ScryLensRequest For(Deck deck, ColorIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(deck);
        return new ScryLensRequest(
            deck.Commanders.Select(commander => commander.Name).ToArray(),
            deck.Entries.Where(entry => entry.Zone == DeckZone.Mainboard)
                .GroupBy(entry => entry.CardName, StringComparer.Ordinal)
                .OrderBy(card => card.Key, StringComparer.Ordinal)
                .Select(card => (card.Key, card.Sum(entry => entry.Quantity)))
                .ToArray(),
            identity)
        {
            ExcludedOracleIds = deck.Entries.Select(entry => entry.OracleId).Distinct().ToArray(),
        };
    }
}
