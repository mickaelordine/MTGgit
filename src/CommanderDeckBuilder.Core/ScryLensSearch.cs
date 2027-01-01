namespace CommanderDeckBuilder.Core;

/// \brief How the found cards are ordered.
public enum ScryLensOrder
{
    /// \brief The best match for the deck and the words.
    BestMatch,

    /// \brief Good cards few decks play first.
    RareGems,

    /// \brief The latest new cards first.
    Newest,

    /// \brief The lowest mana value first.
    ManaValue,

    /// \brief The cheapest in euros first.
    PriceEur,

    /// \brief The cheapest in dollars first.
    PriceUsd,

    /// \brief The cards found for the most reasons first (the deck, the words, the tags…).
    MostSignals,
}

/// \brief How the colors of a card are compared with the asked ones.
public enum ScryLensColorMatch
{
    /// \brief All the asked colors, others allowed ("c:ub").
    AtLeast,

    /// \brief Exactly the asked colors ("c=ub").
    Exactly,

    /// \brief No color but the asked ones ("c&lt;=ub").
    AtMost,
}

/// \brief What is looked for with ScryLens; written as text by ScryLensSearchText. The default is the whole-deck suggestion.
public sealed record ScryLensSearch
{
    /// \brief Gets what the cards should do, in plain words.
    public string Concept { get; init; } = string.Empty;

    /// \brief Gets whether the cards that fit the deck best come first.
    public bool UsesDeck { get; init; } = true;

    /// \brief Gets the names of the cards the found ones must be similar to.
    public IReadOnlyList<string> Like { get; init; } = [];

    /// \brief Gets the Scryfall tags a card must have.
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// \brief Gets groups of tags: a card must have at least one tag of each group.
    public IReadOnlyList<IReadOnlyList<string>> AnyTags { get; init; } = [];

    /// \brief Gets the tags a card must not have.
    public IReadOnlyList<string> NotTags { get; init; } = [];

    /// \brief Gets a word of the type line ("creature", "goblin"); also "permanent" and "noncreature".
    public string? Type { get; init; }

    /// \brief Gets the types left out.
    public IReadOnlyList<string> NotTypes { get; init; } = [];

    /// \brief Gets whether lands are found too.
    public bool IncludesLands { get; init; }

    public decimal? ManaValueMin { get; init; }

    public decimal? ManaValueMax { get; init; }

    public decimal? EurMin { get; init; }

    public decimal? EurMax { get; init; }

    public decimal? UsdMin { get; init; }

    public decimal? UsdMax { get; init; }

    public decimal? PowerMin { get; init; }

    public decimal? PowerMax { get; init; }

    public decimal? ToughnessMin { get; init; }

    /// \brief Gets the colors of the card ("ub", "esper"), or null.
    public string? Colors { get; init; }

    public ScryLensColorMatch ColorMatch { get; init; }

    /// \brief Gets a color identity narrower than the deck's, or null.
    public string? Identity { get; init; }

    public ScryLensColorMatch IdentityMatch { get; init; }

    /// \brief Gets the accepted rarities ("rare"); empty for all.
    public IReadOnlyList<string> Rarities { get; init; } = [];

    public IReadOnlyList<string> NotRarities { get; init; } = [];

    /// \brief Gets a part of the card name.
    public string? Name { get; init; }

    /// \brief Gets texts that must all be in the rules text.
    public IReadOnlyList<string> OracleTexts { get; init; } = [];

    /// \brief Gets a regular expression the rules text must match.
    public string? OraclePattern { get; init; }

    /// \brief Gets texts that must not be in the rules text.
    public IReadOnlyList<string> NotOracleTexts { get; init; } = [];

    /// \brief Gets whose action triggers the card: "you", "opponent" or "any".
    public string? Trigger { get; init; }

    /// \brief Gets the first release date accepted.
    public DateOnly? ReleasedFrom { get; init; }

    /// \brief Gets whether only cards never printed before are found.
    public bool NewOnly { get; init; }

    public bool NoGameChangers { get; init; }

    /// \brief Gets whether cards that make a two-card combo with the deck are left out.
    public bool NoTwoCardCombos { get; init; }

    public ScryLensOrder Order { get; init; }

    /// \brief Gets the operators that were not understood: they have no effect.
    public IReadOnlyList<string> Unknown { get; init; } = [];
}
