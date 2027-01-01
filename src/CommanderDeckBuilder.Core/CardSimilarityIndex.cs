using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace CommanderDeckBuilder.Core;

/// \brief Compares the rules text of every catalog card with the text of a chosen one.
/// \details A card is described by its effects (CardEffects), by its words and word pairs and, when known, by its community
///          tags (OracleTagIndex); all are compared by cosine similarity, where what few cards have weighs more (inverse
///          document frequency). Immutable once built.
public sealed class CardSimilarityIndex
{
    /// \brief How much the effects count against the words.
    private const double EffectShare = 0.55;

    /// \brief How much the community tags count against the effects and words together, for a card that has tags.
    private const double TagShare = 0.4;

    /// \brief Cards below this score have nothing relevant in common.
    private const double MinimumScore = 0.1;

    private static readonly Regex Word = new(@"\{[^}]+\}|[+-]\d+/[+-]\d+|[a-z0-9~]+(?:'[a-z]+)?", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly string[] CardTypes = ["Creature", "Instant", "Sorcery", "Artifact", "Enchantment", "Planeswalker", "Land", "Battle"];

    private readonly CardSearchCandidate[] _cards;
    private readonly IReadOnlyList<string>[] _effects;
    private readonly Dictionary<string, int> _positions;
    private readonly FeatureSpace _effectSpace;
    private readonly FeatureSpace _wordSpace;
    private readonly FeatureSpace _tagSpace;
    private readonly IReadOnlySet<string>[] _tags;
    private readonly IReadOnlyList<string>[] _ownTags;

    /// \brief Reads the text of every card; this is the slow part, a search is fast.
    /// \param cards The catalog cards.
    /// \param tags The community tags of the cards, if known.
    public CardSimilarityIndex(IEnumerable<CardSearchCandidate> cards, OracleTagIndex? tags = null)
    {
        ArgumentNullException.ThrowIfNull(cards);
        _cards = cards.ToArray();
        _positions = new Dictionary<string, int>(_cards.Length, StringComparer.Ordinal);
        for (var position = 0; position < _cards.Length; position++)
        {
            _positions[_cards[position].OracleId] = position;
        }

        var texts = new string[_cards.Length];
        _effects = new IReadOnlyList<string>[_cards.Length];
        Parallel.For(0, _cards.Length, position =>
        {
            texts[position] = CardEffects.Normalize(_cards[position].Name, _cards[position].OracleText);
            _effects[position] = CardEffects.OfNormalized(texts[position]);
        });

        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        _effectSpace = new FeatureSpace(_effects.Select(effects => effects.Select(effect => (long)IdOf(effect, ids)).ToArray()).ToArray());
        ids.Clear();
        _wordSpace = new FeatureSpace(texts.Select(text => WordsAndPairs(text, ids)).ToArray());
        ids.Clear();
        _tags = _cards.Select(card => (IReadOnlySet<string>)(tags?.TagsAndAncestorsOf(card.OracleId) ?? []).Select(OracleTagIndex.EffectNameOf).ToHashSet(StringComparer.OrdinalIgnoreCase)).ToArray();
        _tagSpace = new FeatureSpace(_tags.Select(names => names.Select(name => (long)IdOf(name, ids)).ToArray()).ToArray());
        var cardsWithTag = _tags.SelectMany(names => names).GroupBy(name => name, StringComparer.OrdinalIgnoreCase).ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
        // A tag no other card has filters nothing.
        _ownTags = _cards.Select(card => (IReadOnlyList<string>)(tags?.TagsOf(card.OracleId) ?? []).Select(OracleTagIndex.EffectNameOf).Where(name => cardsWithTag[name] > 1).ToArray()).ToArray();
    }

    /// \brief Finds the cards similar to a chosen one that can be played in the deck.
    /// \param request The chosen card and the filters.
    /// \return The similar cards, closest first, or null when the chosen card is unknown.
    public SimilarCards? Find(SimilarCardsRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!_positions.TryGetValue(request.OracleId, out var chosen))
        {
            return null;
        }

        var effectScores = _effectSpace.CompareWith(chosen);
        var wordScores = _wordSpace.CompareWith(chosen);
        // A card without a known effect is compared by its words only.
        var effectShare = _effects[chosen].Count > 0 ? EffectShare : 0;
        var tagScores = _tagSpace.CompareWith(chosen);
        var tagShare = _tags[chosen].Count > 0 ? TagShare : 0;
        var chosenEffects = _effects[chosen].Union(_ownTags[chosen], StringComparer.OrdinalIgnoreCase).ToArray();
        var excluded = request.ExcludedOracleIds.ToHashSet(StringComparer.Ordinal);
        var cards = Enumerable.Range(0, _cards.Length)
            .Where(position => position != chosen)
            .Select(position => (Position: position, Score: Score(chosen, position,
                (tagShare * tagScores[position]) + ((1 - tagShare) * ((effectShare * effectScores[position]) + ((1 - effectShare) * wordScores[position]))))))
            .Where(item => item.Score >= MinimumScore)
            .OrderByDescending(item => item.Score)
            .ThenBy(item => _cards[item.Position].Name, StringComparer.Ordinal)
            .ThenBy(item => _cards[item.Position].OracleId, StringComparer.Ordinal)
            .Where(item => !excluded.Contains(_cards[item.Position].OracleId)
                && request.RequiredEffects.All(effect => Has(item.Position, effect))
                && CardSearchEligibility.IsEligible(_cards[item.Position], request.CommanderIdentity, enforceColorIdentity: true, onlyCommanders: false))
            .Take(request.Limit)
            .Select(item => new SimilarCard(_cards[item.Position].ToResult(), item.Score, chosenEffects.Where(effect => Has(item.Position, effect)).ToArray()))
            .ToArray();
        return new SimilarCards(chosenEffects, cards);
    }

    /// \brief Whether a card has an effect, recognized in its text or given by the community.
    private bool Has(int card, string effect) => _effects[card].Contains(effect) || _tags[card].Contains(effect);

    /// \brief Lowers the text similarity a little for another card type or a distant mana value.
    private double Score(int chosen, int other, double textSimilarity)
    {
        if (textSimilarity <= 0)
        {
            return 0;
        }

        var (left, right) = (_cards[chosen], _cards[other]);
        var sameType = CardTypes.Any(type => left.TypeLine.Contains(type, StringComparison.Ordinal) && right.TypeLine.Contains(type, StringComparison.Ordinal));
        var manaDistance = (double)Math.Abs(left.ManaValue - right.ManaValue);
        return Math.Min(1, textSimilarity) * (0.8 + (sameType ? 0.1 : 0) + (0.1 / (1 + manaDistance)));
    }

    /// \brief The distinct words of a text and its distinct pairs of consecutive words.
    private static long[] WordsAndPairs(string text, Dictionary<string, int> ids)
    {
        var features = new HashSet<long>();
        var previous = 0;
        foreach (Match match in Word.Matches(text.ToLowerInvariant()))
        {
            var word = IdOf(match.Value, ids);
            features.Add(word);
            if (previous != 0)
            {
                features.Add(((long)previous << 32) | (uint)word);
            }

            previous = word;
        }

        return [.. features];
    }

    /// \brief The number of a name, from 1.
    private static int IdOf(string name, Dictionary<string, int> ids)
    {
        ref var id = ref CollectionsMarshal.GetValueRefOrAddDefault(ids, name, out var known);
        if (!known)
        {
            id = ids.Count;
        }

        return id;
    }

    /// \brief The features of every card, with the cards that have each feature.
    private sealed class FeatureSpace
    {
        private readonly int[][] _features;
        private readonly int[][] _cardsWith;
        private readonly double[] _weights;
        private readonly double[] _lengths;

        /// \param features The distinct features of each card.
        public FeatureSpace(long[][] features)
        {
            var counts = new Dictionary<long, int>();
            foreach (var feature in features.SelectMany(card => card))
            {
                CollectionsMarshal.GetValueRefOrAddDefault(counts, feature, out _)++;
            }

            // What only one card has can match nothing: it only makes that card's text longer.
            var uniqueWeight = Square(Math.Log(1 + features.Length));
            var shared = counts.Where(count => count.Value > 1).ToArray();
            var numbers = new Dictionary<long, int>(shared.Length);
            _weights = new double[shared.Length];
            _cardsWith = new int[shared.Length][];
            for (var number = 0; number < shared.Length; number++)
            {
                numbers[shared[number].Key] = number;
                _weights[number] = Square(Math.Log(1 + ((double)features.Length / shared[number].Value)));
                _cardsWith[number] = new int[shared[number].Value];
            }

            _features = new int[features.Length][];
            _lengths = new double[features.Length];
            var filled = new int[shared.Length];
            for (var card = 0; card < features.Length; card++)
            {
                _features[card] = features[card].Where(numbers.ContainsKey).Select(feature => numbers[feature]).ToArray();
                var length = (features[card].Length - _features[card].Length) * uniqueWeight;
                foreach (var feature in _features[card])
                {
                    _cardsWith[feature][filled[feature]++] = card;
                    length += _weights[feature];
                }

                _lengths[card] = Math.Sqrt(length);
            }
        }

        /// \brief Computes the cosine similarity of every card with a chosen one.
        public double[] CompareWith(int chosen)
        {
            var scores = new double[_features.Length];
            foreach (var feature in _features[chosen])
            {
                foreach (var card in _cardsWith[feature])
                {
                    scores[card] += _weights[feature] / (_lengths[card] * _lengths[chosen]);
                }
            }

            return scores;
        }

        private static double Square(double value) => value * value;
    }
}
