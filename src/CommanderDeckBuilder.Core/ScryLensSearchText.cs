using System.Globalization;
using System.Text.RegularExpressions;

namespace CommanderDeckBuilder.Core;

/// \brief Reads and writes a ScryLens search in the syntax of its site, close to Scryfall's: "t:creature mv&lt;=3
///        otag:draw-engine whenever you draw".
public static partial class ScryLensSearchText
{
    private static readonly string[] RarityOrder = ["common", "uncommon", "rare", "mythic"];

    /// \brief The word that writes each order; the first one of an order is the one written.
    private static readonly (string Word, ScryLensOrder Order)[] Orders =
    [
        ("best", ScryLensOrder.BestMatch), ("rare", ScryLensOrder.RareGems), ("gems", ScryLensOrder.RareGems), ("sleeper", ScryLensOrder.RareGems),
        ("newest", ScryLensOrder.Newest), ("new", ScryLensOrder.Newest), ("mv", ScryLensOrder.ManaValue), ("cmc", ScryLensOrder.ManaValue),
        ("eur", ScryLensOrder.PriceEur), ("price", ScryLensOrder.PriceEur), ("cheapest", ScryLensOrder.PriceEur), ("usd", ScryLensOrder.PriceUsd),
        ("agreement", ScryLensOrder.MostSignals),
    ];

    /// \brief "(otag:a OR otag:b)".
    [GeneratedRegex(@"\(\s*(?<tags>(?:otag|tag|oracletag|function):[\w-]+(?:\s+OR\s+(?:otag|tag|oracletag|function):[\w-]+)+)\s*\)", RegexOptions.IgnoreCase)]
    private static partial Regex TagGroup();

    /// \brief "key:value", "key&lt;=value", with "-" to exclude; the value is a /pattern/, a "quoted text" or a word. The name
    ///        of a similar card goes on, without quotes too, up to the next operator.
    [GeneratedRegex("""
        (?<=^|\s)(?<not>-?)(?:
            (?<key>similar|like):(?:"(?<value>[^"]*)"|(?<value>[^"\s].*?)(?=\s+-?[a-z]+(?:[<>]=?|=|:)\S|$))
          | (?<key>[a-z]+)(?<sign>[<>]=?|=|:)(?:/(?<pattern>(?:\\.|[^/\\])+)/|"(?<value>[^"]*)"|(?<value>[^\s"/]\S*))
        )(?=\s|$)
        """, RegexOptions.IgnoreCase | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Operator();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    /// \brief Reads a search. Words that are not operators are the concept; operators that make no sense go to Unknown.
    /// \param text The typed text.
    public static ScryLensSearch Parse(string? text)
    {
        var search = new ScryLensSearch();
        var rest = TagGroup().Replace(text ?? string.Empty, group =>
        {
            var tags = Regex.Split(group.Groups["tags"].Value, @"\s+OR\s+", RegexOptions.IgnoreCase).Select(tag => tag[(tag.IndexOf(':') + 1)..].ToLowerInvariant());
            search = search with { AnyTags = [.. search.AnyTags, tags.ToArray()] };
            return " ";
        });
        rest = Operator().Replace(rest, match =>
        {
            search = Apply(search, match) ?? search with { Unknown = [.. search.Unknown, match.Value] };
            return " ";
        });
        return search with { Concept = Spaces().Replace(rest, " ").Trim() };
    }

    /// \brief Adds an operator to a search, or gives null when it is not understood.
    private static ScryLensSearch? Apply(ScryLensSearch search, Match match)
    {
        var key = match.Groups["key"].Value.ToLowerInvariant();
        var sign = match.Groups["sign"].Value;
        var excluded = match.Groups["not"].Length > 0;
        if (match.Groups["pattern"] is { Success: true } pattern)
        {
            return key is "o" or "oracle" && !excluded && sign == ":" ? search with { OraclePattern = pattern.Value.Replace("\\/", "/") } : null;
        }

        var value = match.Groups["value"].Value.Trim();
        var word = value.ToLowerInvariant();
        if (value.Length == 0)
        {
            return null;
        }

        return (key, excluded) switch
        {
            ("similar" or "like", false) => search with { Like = Add(search.Like, value) },
            ("otag" or "tag" or "oracletag" or "function", false) => search with { Tags = Add(search.Tags, word) },
            ("otag" or "tag" or "oracletag" or "function", true) => search with { NotTags = Add(search.NotTags, word) },
            ("t" or "type", false) => search.Type is null ? search with { Type = word } : null,
            ("t" or "type", true) => word == "land" ? search with { IncludesLands = false } : search with { NotTypes = Add(search.NotTypes, word) },
            ("o" or "oracle", false) => search with { OracleTexts = Add(search.OracleTexts, value) },
            ("o" or "oracle", true) => search with { NotOracleTexts = Add(search.NotOracleTexts, value) },
            ("name" or "n", false) => search with { Name = value },
            ("mv" or "cmc", false) => Range(sign, value, 1, 0) is { } range
                ? search with { ManaValueMin = range.Minimum ?? search.ManaValueMin, ManaValueMax = range.Maximum ?? search.ManaValueMax } : null,
            ("eur", false) => Range(sign, value, 0.01m, 0) is { } range
                ? search with { EurMin = range.Minimum ?? search.EurMin, EurMax = range.Maximum ?? search.EurMax } : null,
            ("usd", false) => Range(sign, value, 0.01m, 0) is { } range
                ? search with { UsdMin = range.Minimum ?? search.UsdMin, UsdMax = range.Maximum ?? search.UsdMax } : null,
            ("pow" or "power", false) => Range(sign, value, 1, decimal.MinValue) is { } range
                ? search with { PowerMin = range.Minimum ?? search.PowerMin, PowerMax = range.Maximum ?? search.PowerMax } : null,
            ("tou" or "toughness", false) => Range(sign, value, 1, decimal.MinValue) is { Minimum: { } minimum, Maximum: null } ? search with { ToughnessMin = minimum } : null,
            ("c" or "color", false) => ColorMatch(sign, ScryLensColorMatch.AtLeast) is { } colors ? search with { Colors = word, ColorMatch = colors } : null,
            ("id" or "identity", false) => ColorMatch(sign, ScryLensColorMatch.AtMost) is { } identity ? search with { Identity = word, IdentityMatch = identity } : null,
            ("r" or "rarity", _) => WithRarity(search, sign, word, excluded),
            ("trigger" or "trig", false) => word is "you" or "opponent" or "any" ? search with { Trigger = word } : null,
            ("date" or "year", false) => FirstDate(sign, word) is { } date ? search with { ReleasedFrom = date } : null,
            ("include", false) => word is "land" or "lands" ? search with { IncludesLands = true } : null,
            ("deck", false) => word is "on" or "off" ? search with { UsesDeck = word == "on" } : null,
            ("sort" or "order", false) => Orders.Where(order => order.Word == word).Select(order => search with { Order = order.Order }).FirstOrDefault(),
            ("is", false) => word is "firstprint" or "new" ? search with { NewOnly = true } : null,
            ("is", true) => word switch
            {
                "gamechanger" or "gc" => search with { NoGameChangers = true },
                "combo" => search with { NoTwoCardCombos = true },
                "land" or "lands" => search with { IncludesLands = false },
                _ => null,
            },
            _ => null,
        };
    }

    /// \brief Writes a search; reading it again gives the same search.
    /// \param search The search.
    public static string Format(ScryLensSearch search)
    {
        ArgumentNullException.ThrowIfNull(search);
        var parts = new List<string>();
        parts.AddRange(search.Like.Select(name => $"similar:\"{name}\""));
        AddText(parts, "t:", search.Type);
        parts.AddRange(search.NotTypes.Select(type => "-t:" + Quoted(type)));
        AddRange(parts, "mv", search.ManaValueMin, search.ManaValueMax);
        AddRange(parts, "eur", search.EurMin, search.EurMax);
        AddRange(parts, "usd", search.UsdMin, search.UsdMax);
        AddText(parts, "c" + Sign(search.ColorMatch, ":"), search.Colors);
        AddText(parts, "id" + Sign(search.IdentityMatch, ">="), search.Identity);
        parts.AddRange(search.Rarities.Select(rarity => "r:" + rarity));
        parts.AddRange(search.NotRarities.Select(rarity => "-r:" + rarity));
        AddRange(parts, "pow", search.PowerMin, search.PowerMax);
        AddRange(parts, "tou", search.ToughnessMin, null);
        parts.AddRange(search.Tags.Select(tag => "otag:" + tag));
        parts.AddRange(search.AnyTags.Where(tags => tags.Count > 0).Select(tags =>
            tags.Count == 1 ? "otag:" + tags[0] : "(" + string.Join(" OR ", tags.Select(tag => "otag:" + tag)) + ")"));
        parts.AddRange(search.NotTags.Select(tag => "-otag:" + tag));
        AddText(parts, "name:", search.Name);
        parts.AddRange(search.OracleTexts.Select(text => $"o:\"{text}\""));
        if (search.OraclePattern is { } pattern)
        {
            parts.Add($"o:/{pattern.Replace("/", "\\/")}/");
        }

        parts.AddRange(search.NotOracleTexts.Select(text => $"-o:\"{text}\""));
        AddText(parts, "trigger:", search.Trigger);
        AddText(parts, "date>=", search.ReleasedFrom?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        AddIf(parts, search.IncludesLands, "include:lands");
        AddIf(parts, search.NewOnly, "is:firstprint");
        AddIf(parts, search.NoGameChangers, "-is:gamechanger");
        AddIf(parts, search.NoTwoCardCombos, "-is:combo");
        AddIf(parts, !search.UsesDeck, "deck:off");
        AddIf(parts, search.Order != ScryLensOrder.BestMatch, "sort:" + Orders.First(order => order.Order == search.Order).Word);
        AddIf(parts, search.Concept.Length > 0, search.Concept);
        parts.AddRange(search.Unknown);
        return string.Join(' ', parts);
    }

    private static IReadOnlyList<string> Add(IReadOnlyList<string> values, string value) =>
        values.Contains(value, StringComparer.OrdinalIgnoreCase) ? values : [.. values, value];

    /// \brief Turns a comparison into a range; "less than 3" is "at most 3 minus the step".
    private static (decimal? Minimum, decimal? Maximum)? Range(string sign, string value, decimal step, decimal lowest)
    {
        if (!decimal.TryParse(value, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) || number < lowest)
        {
            return null;
        }

        return sign switch
        {
            "<=" => (null, number),
            "<" => (null, Math.Max(lowest, number - step)),
            ">=" => (number, null),
            ">" => (number + step, null),
            _ => (number, number),
        };
    }

    private static ScryLensColorMatch? ColorMatch(string sign, ScryLensColorMatch colon) => sign switch
    {
        ":" => colon,
        "=" => ScryLensColorMatch.Exactly,
        "<=" => ScryLensColorMatch.AtMost,
        ">=" => ScryLensColorMatch.AtLeast,
        _ => null,
    };

    private static ScryLensSearch? WithRarity(ScryLensSearch search, string sign, string word, bool excluded)
    {
        var index = Array.FindIndex(RarityOrder, rarity => rarity == word || (word.Length == 1 && rarity.StartsWith(word, StringComparison.Ordinal)));
        if (index < 0)
        {
            return null;
        }

        if (excluded)
        {
            return sign is ":" or "=" ? search with { NotRarities = Add(search.NotRarities, RarityOrder[index]) } : null;
        }

        var rarities = sign switch
        {
            ">=" => RarityOrder[index..],
            ">" => RarityOrder[(index + 1)..],
            "<=" => RarityOrder[..(index + 1)],
            "<" => RarityOrder[..index],
            _ => [RarityOrder[index]],
        };
        return rarities.Length == 0 ? null : search with { Rarities = rarities.Aggregate(search.Rarities, Add) };
    }

    /// \brief Only "from a date on" can be asked: "date>=2025", "date>2024", "date>=2025-03-01".
    private static DateOnly? FirstDate(string sign, string word)
    {
        if (sign is not (">=" or ">"))
        {
            return null;
        }

        if (DateOnly.TryParseExact(word, "yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var year))
        {
            return sign == ">" ? year.AddYears(1) : year;
        }

        return DateOnly.TryParseExact(word, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? (sign == ">" ? day.AddDays(1) : day) : null;
    }

    /// \brief "At least" is ":" for the colors, but ">=" for the identity ("id:ub" means "at most", as on Scryfall).
    private static string Sign(ScryLensColorMatch match, string atLeast) => match switch
    {
        ScryLensColorMatch.Exactly => "=",
        ScryLensColorMatch.AtMost => "<=",
        _ => atLeast,
    };

    private static string Quoted(string value) => value.Any(char.IsWhiteSpace) ? $"\"{value}\"" : value;

    private static void AddText(List<string> parts, string key, string? value) => AddIf(parts, !string.IsNullOrEmpty(value), key + Quoted(value ?? string.Empty));

    private static void AddIf(List<string> parts, bool condition, string part)
    {
        if (condition)
        {
            parts.Add(part);
        }
    }

    private static void AddRange(List<string> parts, string key, decimal? minimum, decimal? maximum)
    {
        if (minimum is not null && minimum == maximum)
        {
            parts.Add(key + "=" + Number(minimum.Value));
            return;
        }

        AddIf(parts, minimum is not null, key + ">=" + Number(minimum ?? 0));
        AddIf(parts, maximum is not null, key + "<=" + Number(maximum ?? 0));
    }

    private static string Number(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
