namespace CommanderDeckBuilder.Core;

/// \brief A community tag of Scryfall ("removal-creature"): what the cards that have it do.
/// \param Id The Scryfall id.
/// \param Slug The name.
/// \param ParentIds The wider tags it belongs to ("removal").
public sealed record OracleTag(string Id, string Slug, IReadOnlyList<string> ParentIds);

/// \brief The community tags of every card, without those that do not tell what a card does (cycles, characters, trivia).
public sealed class OracleTagIndex
{
    /// \brief Tags left out together with every tag below them.
    private static readonly HashSet<string> OtherSubjects = new(StringComparer.Ordinal)
    {
        "cycle", "card-names", "type-errata", "un-design", "digital-only-mechanics", "draft-signpost", "face-commander", "alt-commander",
    };

    /// \brief Single tags left out.
    private static readonly HashSet<string> Trivia = new(StringComparer.Ordinal)
    {
        "alliteration", "dnd-character", "multi-character-card", "player-spotlight", "namesake-spell", "aesthetic-counter", "unique-counter",
        "triggered-ability", "activated-ability", "meme", "fun-ruling", "unique-cr-reference",
    };

    private static readonly string[] TriviaPrefixes = ["cycle-", "mega-cycle-", "vanity-", "namesake-"];
    private static readonly string[] TriviaSuffixes = ["-character", "-reference"];

    private readonly Dictionary<string, OracleTag> _tags;
    private readonly Dictionary<string, IReadOnlyList<string>> _lineages = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<OracleTag>> _tagsOfCard = new(StringComparer.Ordinal);

    /// \brief Reads the tags.
    /// \param tags Every tag.
    /// \param taggings Which card has which tag; a tagging of an unknown tag is ignored.
    public OracleTagIndex(IEnumerable<OracleTag> tags, IEnumerable<(string OracleId, string TagId)> taggings)
    {
        ArgumentNullException.ThrowIfNull(tags);
        ArgumentNullException.ThrowIfNull(taggings);
        _tags = tags.ToDictionary(tag => tag.Id, StringComparer.Ordinal);
        foreach (var tag in _tags.Values)
        {
            var lineage = LineageOf(tag);
            if (!IsTrivia(tag.Slug) && !lineage.Any(OtherSubjects.Contains))
            {
                _lineages[tag.Id] = lineage.Where(slug => !IsTrivia(slug)).ToArray();
            }
        }

        foreach (var (oracleId, tagId) in taggings)
        {
            if (!_lineages.ContainsKey(tagId))
            {
                continue;
            }

            if (!_tagsOfCard.TryGetValue(oracleId, out var own))
            {
                _tagsOfCard[oracleId] = own = [];
            }

            own.Add(_tags[tagId]);
        }
    }

    /// \brief The names of the tags given to a card, in alphabetical order.
    public IReadOnlyList<string> TagsOf(string oracleId) =>
        _tagsOfCard.TryGetValue(oracleId, out var own) ? own.Select(tag => tag.Slug).Distinct().Order(StringComparer.Ordinal).ToArray() : [];

    /// \brief The names of the tags given to a card and of every wider tag they belong to.
    public IReadOnlyCollection<string> TagsAndAncestorsOf(string oracleId) =>
        _tagsOfCard.TryGetValue(oracleId, out var own) ? own.SelectMany(tag => _lineages[tag.Id]).ToHashSet(StringComparer.Ordinal) : [];

    /// \brief A tag written as an effect: "sacrifice-outlet" is "Sacrifice outlet".
    public static string EffectNameOf(string slug) => string.IsNullOrEmpty(slug) ? string.Empty : char.ToUpperInvariant(slug[0]) + slug[1..].Replace('-', ' ');

    private static bool IsTrivia(string slug) =>
        Trivia.Contains(slug)
        || TriviaPrefixes.Any(prefix => slug.StartsWith(prefix, StringComparison.Ordinal))
        || TriviaSuffixes.Any(suffix => slug.EndsWith(suffix, StringComparison.Ordinal));

    /// \brief A tag and everything above it, each once.
    private HashSet<string> LineageOf(OracleTag tag)
    {
        var lineage = new HashSet<string>(StringComparer.Ordinal);
        var waiting = new Stack<OracleTag>([tag]);
        while (waiting.TryPop(out var current))
        {
            if (!lineage.Add(current.Slug))
            {
                continue;
            }

            foreach (var parentId in current.ParentIds)
            {
                if (_tags.TryGetValue(parentId, out var parent))
                {
                    waiting.Push(parent);
                }
            }
        }

        return lineage;
    }
}
