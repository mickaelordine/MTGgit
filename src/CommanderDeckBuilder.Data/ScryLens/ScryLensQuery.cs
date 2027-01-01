using System.Globalization;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Data;

/// \brief A question for the engine, in its own JSON format (QueryRequest in the engine's sources). What is null is not asked.
/// \param ForDeckText The deck the cards must fit ("Commander", "Deck" sections); null to only filter.
/// \param Ci The color identity the cards must be within ("BR", "C" for colorless).
/// \param Top How many cards to return.
public sealed record ScryLensQuery(
    [property: JsonPropertyName("for_deck_text")] string? ForDeckText,
    [property: JsonPropertyName("ci")] string Ci,
    [property: JsonPropertyName("top")] int Top)
{
    [JsonPropertyName("concept")]
    public string? Concept { get; init; }

    [JsonPropertyName("tags")]
    public IReadOnlyList<string>? Tags { get; init; }

    [JsonPropertyName("any_tags")]
    public IReadOnlyList<IReadOnlyList<string>>? AnyTags { get; init; }

    [JsonPropertyName("not_tags")]
    public IReadOnlyList<string>? NotTags { get; init; }

    [JsonPropertyName("like")]
    public IReadOnlyList<string>? Like { get; init; }

    [JsonPropertyName("combo_deck_text")]
    public string? ComboDeckText { get; init; }

    [JsonPropertyName("ci_filter")]
    public string? CiFilter { get; init; }

    [JsonPropertyName("ci_mode")]
    public string? CiMode { get; init; }

    [JsonPropertyName("colors")]
    public string? Colors { get; init; }

    [JsonPropertyName("color_mode")]
    public string? ColorMode { get; init; }

    [JsonPropertyName("mv_min")]
    public decimal? MvMin { get; init; }

    [JsonPropertyName("mv_max")]
    public decimal? MvMax { get; init; }

    [JsonPropertyName("usd_min")]
    public decimal? UsdMin { get; init; }

    [JsonPropertyName("usd_max")]
    public decimal? UsdMax { get; init; }

    [JsonPropertyName("eur_min")]
    public decimal? EurMin { get; init; }

    [JsonPropertyName("eur_max")]
    public decimal? EurMax { get; init; }

    [JsonPropertyName("rarities")]
    public IReadOnlyList<string>? Rarities { get; init; }

    [JsonPropertyName("not_rarities")]
    public IReadOnlyList<string>? NotRarities { get; init; }

    [JsonPropertyName("not_oracle_contains")]
    public IReadOnlyList<string>? NotOracleContains { get; init; }

    [JsonPropertyName("power_min")]
    public decimal? PowerMin { get; init; }

    [JsonPropertyName("power_max")]
    public decimal? PowerMax { get; init; }

    [JsonPropertyName("toughness_min")]
    public decimal? ToughnessMin { get; init; }

    [JsonPropertyName("card_types")]
    public IReadOnlyList<string>? CardTypes { get; init; }

    [JsonPropertyName("not_types")]
    public IReadOnlyList<string>? NotTypes { get; init; }

    [JsonPropertyName("trigger_subject")]
    public string? TriggerSubject { get; init; }

    [JsonPropertyName("released_after")]
    public string? ReleasedAfter { get; init; }

    [JsonPropertyName("name_contains")]
    public string? NameContains { get; init; }

    [JsonPropertyName("sort")]
    public string? Sort { get; init; }

    [JsonPropertyName("new_only")]
    public bool NewOnly { get; init; }

    [JsonPropertyName("no_gc")]
    public bool NoGc { get; init; }

    [JsonPropertyName("exclude_lands")]
    public bool ExcludeLands { get; init; }

    [JsonPropertyName("exclude_two_card_combos")]
    public bool ExcludeTwoCardCombos { get; init; }

    [JsonPropertyName("strict_structured")]
    public bool StrictStructured { get; init; }

    /// \brief Gets the regular expressions the rules text must match, all of them.
    [JsonIgnore]
    public IReadOnlyList<string> OraclePatterns { get; init; } = [];

    /// \brief Tells the engine to use the cards matching OraclePatterns.
    [JsonPropertyName("use_js_mask")]
    public bool UsesOraclePatterns => OraclePatterns.Count > 0;

    /// \brief Gets whether there is something to rank the cards by; otherwise they are only filtered.
    [JsonIgnore]
    public bool IsRanked => ForDeckText is not null || Concept is not null || Like is not null;

    /// \brief Writes the question for a request.
    /// \param request The deck and the search.
    /// \param top How many cards to return.
    /// \param similarTo The card of the request's SimilarToOracleId, or null.
    public static ScryLensQuery For(ScryLensRequest request, int top, CardSearchCandidate? similarTo = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        var search = request.Search;
        var colors = string.Concat(request.CommanderIdentity.ColorsInWubrgOrder());
        var deck = DeckTextOf(request);
        var query = new ScryLensQuery(search.UsesDeck ? deck : null, colors.Length == 0 ? "C" : colors, top)
        {
            ComboDeckText = deck,
            Concept = search.Concept.Length == 0 ? null : search.Concept,
            Like = Any(similarTo is null ? search.Like : [similarTo.Name, .. search.Like]),
            Tags = Any(search.Tags),
            AnyTags = Any(search.AnyTags),
            NotTags = Any(search.NotTags),
            CiFilter = search.Identity,
            CiMode = search.Identity is null ? null : ModeOf(search.IdentityMatch),
            Colors = search.Colors,
            ColorMode = search.Colors is null ? null : ModeOf(search.ColorMatch),
            MvMin = search.ManaValueMin,
            MvMax = search.ManaValueMax,
            UsdMin = search.UsdMin,
            UsdMax = search.UsdMax,
            EurMin = search.EurMin,
            EurMax = search.EurMax,
            Rarities = Any(search.Rarities),
            NotRarities = Any(search.NotRarities),
            NotOracleContains = Any(search.NotOracleTexts),
            OraclePatterns = [.. search.OracleTexts.Select(Regex.Escape), .. search.OraclePattern is { } pattern ? [pattern] : Array.Empty<string>()],
            PowerMin = search.PowerMin,
            PowerMax = search.PowerMax,
            ToughnessMin = search.ToughnessMin,
            CardTypes = search.Type is { } type ? [type] : null,
            NotTypes = Any(search.NotTypes),
            TriggerSubject = search.Trigger,
            ReleasedAfter = search.ReleasedFrom?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            NameContains = search.Name,
            NewOnly = search.NewOnly,
            NoGc = search.NoGameChangers,
            ExcludeTwoCardCombos = search.NoTwoCardCombos,
            ExcludeLands = !search.IncludesLands && !IsLand(search.Type) && !IsLand(similarTo?.TypeLine),
            StrictStructured = true,
        };
        return query with { Sort = SortOf(search.Order, query.IsRanked) };
    }

    /// \brief The deck as the engine reads it.
    public static string DeckTextOf(ScryLensRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        string[] lines = ["Commander", .. request.Commanders.Select(name => $"1 {name}"), "", "Deck", .. request.Mainboard.Select(card => $"{card.Quantity} {card.Name}")];
        return string.Join('\n', lines);
    }

    private static IReadOnlyList<T>? Any<T>(IReadOnlyList<T> values) => values.Count == 0 ? null : values;

    private static bool IsLand(string? type) => type?.Contains("land", StringComparison.OrdinalIgnoreCase) == true;

    private static string ModeOf(ScryLensColorMatch match) => match switch
    {
        ScryLensColorMatch.Exactly => "exact",
        ScryLensColorMatch.AtMost => "subset",
        _ => "at_least",
    };

    private static string SortOf(ScryLensOrder order, bool ranked) => order switch
    {
        ScryLensOrder.RareGems => "sleeper",
        ScryLensOrder.Newest => "newest",
        ScryLensOrder.ManaValue => "mv",
        ScryLensOrder.PriceEur => "price_eur",
        ScryLensOrder.PriceUsd => "price_usd",
        ScryLensOrder.MostSignals when ranked => "agreement",
        _ => ranked ? "rrf" : "edhrec",
    };
}

/// \brief A card found by the engine.
/// \param Name The card name.
/// \param Score The fused rank; only its order and proportions mean something. Null when the cards were only filtered.
/// \param Groups Why it was found: "like" (similar to the asked card), "for_deck" (right for the deck).
/// \param Tags Scryfall's tags of the card.
public sealed record ScryLensHit(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("rrf_score")] double? Score,
    [property: JsonPropertyName("channel_groups")] IReadOnlyList<string>? Groups,
    [property: JsonPropertyName("functional_tags")] IReadOnlyList<string> Tags)
{
    [JsonPropertyName("price_eur")]
    public decimal? PriceEur { get; init; }

    [JsonPropertyName("price_usd")]
    public decimal? PriceUsd { get; init; }

    [JsonPropertyName("game_changer")]
    public bool GameChanger { get; init; }

    [JsonPropertyName("is_sleeper")]
    public bool IsSleeper { get; init; }

    [JsonPropertyName("is_new_release")]
    public bool IsNewRelease { get; init; }

    /// \brief Gets the cards of the deck it makes a two-card combo with, or null.
    [JsonPropertyName("two_card_combo_with")]
    public IReadOnlyList<string>? ComboWith { get; init; }
}
