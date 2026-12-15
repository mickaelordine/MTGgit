namespace CommanderDeckBuilder.Core;

/// \brief The share of one color among the colored pips of the deck.
/// \param Color W, U, B, R or G.
/// \param Pips The pips of that color (copies counted; a hybrid symbol gives a share).
/// \param Share The pips of that color over all the colored pips (0…1).
public sealed record ColorShare(char Color, double Pips, double Share);

/// \brief The nonland cards of one mana value (the last bucket is 8+), per color.
public sealed class ManaCurveBucket
{
    /// \brief The colorless series: cards without a colored symbol.
    public const char Colorless = 'C';

    private readonly IReadOnlyDictionary<char, int> _byColor;

    internal ManaCurveBucket(int manaValue, int cards, IReadOnlyDictionary<char, int> byColor)
    {
        ManaValue = manaValue;
        Cards = cards;
        _byColor = byColor;
    }

    /// \brief Gets the mana value (8 stands for 8 or more).
    public int ManaValue { get; }

    /// \brief Gets the cards of this mana value (copies counted).
    public int Cards { get; }

    /// \brief Gets the cards of a color (a multicolored card counts in each of its colors).
    /// \param color W, U, B, R, G, or C for the colorless cards.
    /// \return The cards.
    public int Count(char color) => _byColor.GetValueOrDefault(char.ToUpperInvariant(color));
}

/// \brief The mana statistics of the Info section: color shares, curve per color, tipping point and lands.
/// \details Only the cards in the deck count: the Commander(s) and the Mainboard (Sideboard and Considering are left out).
public sealed class DeckManaProfile
{
    /// \brief The highest mana value with its own bucket; the last bucket holds this one and above.
    public const int CurveTop = 8;

    private DeckManaProfile(
        IReadOnlyList<ColorShare> colorShares, IReadOnlyList<ManaCurveBucket> curve, int tippingPoint, double averageManaValue, int librarySize, int lands)
    {
        ColorShares = colorShares;
        Curve = curve;
        TippingPoint = tippingPoint;
        AverageManaValue = averageManaValue;
        LibrarySize = librarySize;
        Lands = lands;
    }

    /// \brief Gets the colors with pips, in WUBRG order.
    public IReadOnlyList<ColorShare> ColorShares { get; }

    /// \brief Gets the nonland cards of the Mainboard by mana value 0…7 and 8+.
    public IReadOnlyList<ManaCurveBucket> Curve { get; }

    /// \brief Gets the median mana value of the nonland cards of the Mainboard (at least 1, at most 8).
    public int TippingPoint { get; }

    /// \brief Gets the average mana value of the nonland cards of the Mainboard (0 without any).
    public double AverageManaValue { get; }

    /// \brief Gets the cards of the library: the Mainboard, copies counted (the Commander is not drawn).
    public int LibrarySize { get; }

    /// \brief Gets the lands of the library (a double-faced card with a land face counts).
    public int Lands { get; }

    /// \brief Computes the profile of a deck.
    /// \param deck The deck.
    /// \param manaCosts The mana costs of its cards by oracle id (a card missing here has no colored pip).
    /// \return The profile.
    public static DeckManaProfile Of(Deck deck, IReadOnlyDictionary<string, string> manaCosts)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(manaCosts);
        ManaPips PipsOf(DeckCardEntry entry) => ManaSymbols.Parse(manaCosts.GetValueOrDefault(entry.OracleId));

        var inDeck = deck.Entries.Where(entry => entry.Zone is DeckZone.Commander or DeckZone.Mainboard).ToArray();
        var pips = ManaPips.Wubrg.ToDictionary(color => color, color => inDeck.Sum(entry => PipsOf(entry)[color] * entry.Quantity));
        var totalPips = pips.Values.Sum();
        var shares = ManaPips.Wubrg.Where(color => pips[color] > 0).Select(color => new ColorShare(color, pips[color], pips[color] / totalPips)).ToArray();

        var library = inDeck.Where(entry => entry.Zone == DeckZone.Mainboard).ToArray();
        var spells = library.Where(entry => !IsLand(entry.CardTypeLine)).ToArray();
        var curve = Enumerable.Range(0, CurveTop + 1).Select(manaValue =>
        {
            var cards = spells.Where(entry => BucketOf(entry.ManaValue) == manaValue).ToArray();
            var byColor = cards
                .SelectMany(entry => (PipsOf(entry).Colors is { Count: > 0 } colors ? colors : [ManaCurveBucket.Colorless]).Select(color => (color, entry.Quantity)))
                .GroupBy(pair => pair.color)
                .ToDictionary(group => group.Key, group => group.Sum(pair => pair.Quantity));
            return new ManaCurveBucket(manaValue, cards.Sum(entry => entry.Quantity), byColor);
        }).ToArray();

        var spellCount = spells.Sum(entry => entry.Quantity);
        var average = spellCount == 0 ? 0 : (double)spells.Sum(entry => entry.ManaValue * entry.Quantity) / spellCount;
        return new DeckManaProfile(shares, curve, TippingPointOf(curve, spellCount), average, library.Sum(entry => entry.Quantity),
            library.Where(entry => IsLand(entry.CardTypeLine)).Sum(entry => entry.Quantity));
    }

    /// \brief Gets whether a type line is a land on any face ("Sorcery // Land" counts, as on edhpowerlevel.com).
    /// \param typeLine The type line.
    /// \return True for a land.
    public static bool IsLand(string typeLine) => typeLine.Contains("Land", StringComparison.Ordinal);

    /// \brief Gets the curve bucket of a mana value (the last one holds 8 and above).
    internal static int BucketOf(decimal manaValue) => (int)Math.Min(CurveTop, Math.Floor(manaValue));

    /// \brief The smallest mana value with at least half of the nonland cards at or below it, kept within 1…8.
    private static int TippingPointOf(IReadOnlyList<ManaCurveBucket> curve, int spellCount)
    {
        var seen = 0;
        foreach (var bucket in curve)
        {
            seen += bucket.Cards;
            if (spellCount > 0 && seen * 2 >= spellCount)
            {
                return Math.Max(1, bucket.ManaValue);
            }
        }

        return 1;
    }
}
