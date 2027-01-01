using System.Text.Json.Serialization;
using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Data;

/// \brief The engine's report on a deck ("gaps"), in its own words.
public sealed record ScryLensReport(
    [property: JsonPropertyName("bracket")] ScryLensReport.BracketPart Bracket,
    [property: JsonPropertyName("missing_from_oracle")] IReadOnlyList<string> Missing,
    [property: JsonPropertyName("legality_issues")] IReadOnlyList<string> Issues,
    [property: JsonPropertyName("roles")] IReadOnlyDictionary<string, IReadOnlyList<string>> Roles,
    [property: JsonPropertyName("top_functional_tags")] IReadOnlyList<ScryLensReport.TagPart> Tags,
    [property: JsonPropertyName("gaps")] IReadOnlyList<ScryLensReport.GapPart> Gaps)
{
    /// \brief The roles shown, in order, with the usual number of cards ScryLens's site uses.
    private static readonly (string Id, string Name, int? Usual, bool OnlyBlue)[] KnownRoles =
    [
        ("ramp", "Ramp", 8, false), ("draw_engine", "Card draw", 8, false), ("spot_removal", "Spot removal", 6, false), ("board_wipe", "Board wipes", 3, false),
        ("stack_counters", "Counterspells", 3, true), ("graveyard_hate", "Graveyard hate", 2, false), ("phasing_protection", "Phasing and protection", null, false),
        ("lifegain", "Lifegain and drain", null, false), ("token_producer", "Token makers", null, false), ("token_payoff", "Token payoffs", null, false),
        ("draw_matters", "Draw payoffs", null, false), ("second_draw_matters", "Second draw payoffs", null, false), ("own_draw_damage", "Draws into damage", null, false),
        ("own_draw_board", "Draws into tokens", null, false), ("opponent_draw_trigger", "Punishes opponents' draws", null, false), ("self_life_loss", "Life payment", null, false),
    ];

    private static readonly Dictionary<string, string> GapTitles = new(StringComparer.Ordinal)
    {
        ["own_draw_payoffs"] = "Thin draw payoffs",
        ["draw_engine_with_damage"] = "Draw engines with an effect on the board",
        ["token_payoffs"] = "Few token payoffs",
        ["board_wipes"] = "Light on board wipes",
        ["graveyard_hate"] = "Light on graveyard hate",
        ["four_drop_crowding"] = "Crowded at 4 mana",
        ["ramp"] = "Light on ramp",
        ["spot_removal"] = "Light on spot removal",
        ["stack_counters"] = "Light on counterspells",
        ["lifegain_offset"] = "Heavy life payment",
        ["game_changers_over_cap"] = "Many Game Changers",
    };

    /// \brief Tells the report in plain words.
    /// \param identity The deck's color identity.
    /// \param combos The combos of the deck.
    /// \param completers The cards that would complete a combo.
    /// \param dataDate The date of the data.
    public DeckAnalysis ToAnalysis(ColorIdentity identity, DeckCombos combos, IReadOnlyList<SimilarCard> completers, string dataDate)
    {
        ArgumentNullException.ThrowIfNull(identity);
        return new DeckAnalysis(
            new DeckBracket(Bracket.Level, Bracket.Label, Bracket.Reasons),
            [.. Issues.Select(issue => char.ToUpperInvariant(issue[0]) + issue[1..]), .. Missing.Select(name => $"ScryLens does not know {name}: it may be newer than its data.")],
            RolesFor(identity.ColorsInWubrgOrder().Contains('U')),
            Gaps.Select(gap => new DeckGap(GapTitles.GetValueOrDefault(gap.Id) ?? OracleTagIndex.EffectNameOf(gap.Id.Replace('_', '-')), gap.Severity, gap.Summary, gap.Query?.ToSearch())).ToArray(),
            Tags.Select(tag => new ScryLensTag(tag.Tag, tag.Count, string.Empty)).ToArray(),
            combos,
            completers,
            dataDate);
    }

    /// \brief A role with a usual number is always told, the others only when the deck has them.
    private DeckRole[] RolesFor(bool isBlue) => KnownRoles
        .Select(role => new DeckRole(role.Name, role.OnlyBlue && !isBlue ? null : role.Usual, Roles.GetValueOrDefault(role.Id) ?? []))
        .Where(role => role.Usual is not null || role.Cards.Count > 0)
        .ToArray();

    public sealed record BracketPart(
        [property: JsonPropertyName("level")] int Level,
        [property: JsonPropertyName("label")] string Label,
        [property: JsonPropertyName("reasons")] IReadOnlyList<string> Reasons);

    public sealed record TagPart([property: JsonPropertyName("tag")] string Tag, [property: JsonPropertyName("count")] int Count);

    public sealed record GapPart(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("severity")] string Severity,
        [property: JsonPropertyName("summary")] string Summary,
        [property: JsonPropertyName("query")] GapQuery? Query);

    /// \brief The cards that fill a gap.
    public sealed record GapQuery(
        [property: JsonPropertyName("tags_all")] IReadOnlyList<string>? Tags,
        [property: JsonPropertyName("any_tag_groups")] IReadOnlyList<IReadOnlyList<string>>? AnyTags,
        [property: JsonPropertyName("card_types")] IReadOnlyList<string>? Types,
        [property: JsonPropertyName("mv_max")] decimal? ManaValueMax,
        [property: JsonPropertyName("no_gc")] bool NoGameChangers,
        [property: JsonPropertyName("exclude_lands")] bool ExcludesLands)
    {
        /// \brief Writes it as a search; the cards that fit the deck best come first.
        public ScryLensSearch ToSearch() => new()
        {
            Tags = Tags ?? [],
            AnyTags = AnyTags ?? [],
            Type = Types?.FirstOrDefault(),
            ManaValueMax = ManaValueMax,
            NoGameChangers = NoGameChangers,
            IncludesLands = !ExcludesLands,
        };
    }
}

/// \brief The combos the engine finds for a deck ("check_combos").
public sealed record ScryLensCombos(
    [property: JsonPropertyName("snapshot_date")] string Date,
    [property: JsonPropertyName("present_count")] int PresentCount,
    [property: JsonPropertyName("conditional_count")] int ConditionalCount,
    [property: JsonPropertyName("one_card_away_count")] int OneCardAwayCount,
    [property: JsonPropertyName("present")] IReadOnlyList<ScryLensCombo> Present,
    [property: JsonPropertyName("conditional")] IReadOnlyList<ScryLensCombo> Conditional,
    [property: JsonPropertyName("one_card_away")] IReadOnlyList<ScryLensCombo> OneCardAway)
{
    /// \brief How many combos of each kind are listed.
    private const int Shown = 30;

    /// \brief How many combos of a completing card are told.
    private const int ToldCombos = 2;

    /// \brief Gives the combos of the deck, the most played first.
    public DeckCombos ToDeckCombos() => new(PresentCount, ConditionalCount, MostPlayed(Present), MostPlayed(Conditional));

    /// \brief Gives each card that would complete combos, with what they do; those of the most played combos first.
    public IEnumerable<(string Name, IReadOnlyList<string> Combos)> Completers() => OneCardAway
        .Where(combo => combo.Missing is not null)
        .OrderByDescending(combo => combo.Popularity)
        .GroupBy(combo => combo.Missing!, StringComparer.Ordinal)
        .Select(card => (card.Key, Tell(card.Key, card.ToArray())));

    private static IReadOnlyList<string> Tell(string name, ScryLensCombo[] combos)
    {
        var told = combos.Take(ToldCombos).Select(combo => $"With {string.Join(" + ", combo.Cards.Where(card => card != name))}: {combo.Result}");
        var more = combos.Length - ToldCombos;
        return more > 0 ? [.. told, more == 1 ? "1 more combo" : $"{more} more combos"] : told.ToArray();
    }

    private static DeckCombo[] MostPlayed(IReadOnlyList<ScryLensCombo> combos) => combos
        .OrderByDescending(combo => combo.Popularity)
        .Take(Shown)
        .Select(combo => new DeckCombo(combo.Cards, combo.Result, combo.Popularity, combo.HasPrerequisites, Uri.TryCreate(combo.Address, UriKind.Absolute, out var address) ? address : null))
        .ToArray();
}

/// \brief A combo as the engine tells it.
public sealed record ScryLensCombo(
    [property: JsonPropertyName("url")] string Address,
    [property: JsonPropertyName("cards")] IReadOnlyList<string> Cards,
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("popularity")] int Popularity,
    [property: JsonPropertyName("has_notable_prereq")] bool HasPrerequisites,
    [property: JsonPropertyName("missing_card")] string? Missing);
