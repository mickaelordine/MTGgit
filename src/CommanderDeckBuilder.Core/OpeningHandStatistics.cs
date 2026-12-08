using System.Collections.Immutable;

namespace CommanderDeckBuilder.Core;

/// \brief What many simulated opening hands of a deck look like: how many lands they hold.
public sealed record OpeningHandStatistics
{
    private OpeningHandStatistics(ImmutableArray<int> landCounts)
    {
        LandCounts = landCounts;
    }

    /// \brief Gets how many hands were simulated.
    public int Hands => LandCounts.Sum();

    /// \brief Gets, for 0 to 7 lands, how many hands had that many lands.
    public ImmutableArray<int> LandCounts { get; }

    /// \brief Gets the share of hands (0 to 1) with 2, 3 or 4 lands.
    public double ShareWithTwoToFourLands => Hands == 0 ? 0 : (double)LandCounts.Skip(2).Take(3).Sum() / Hands;

    /// \brief Simulates opening hands: each is the top seven cards of a freshly shuffled library.
    /// \param library The library cards, one per copy.
    /// \param hands How many hands to simulate.
    /// \param seed The seed of the shuffles.
    /// \return The statistics of the hands.
    public static OpeningHandStatistics Simulate(IEnumerable<PlaytestCardInfo> library, int hands = 1000, int seed = 0)
    {
        ArgumentNullException.ThrowIfNull(library);
        ArgumentOutOfRangeException.ThrowIfLessThan(hands, 1);
        var cards = library.ToArray();
        var counts = new int[PlaytestState.OpeningHandSize + 1];
        var random = new PlaytestRandom(seed);
        for (var hand = 0; hand < hands; hand++)
        {
            (var shuffled, random) = random.Shuffle(cards);
            counts[shuffled.Take(PlaytestState.OpeningHandSize).Count(IsLand)]++;
        }

        return new OpeningHandStatistics(counts.ToImmutableArray());
    }

    /// \brief Gets whether a card counts as a land in hand: its front face is a land ("Instant // Land" is not).
    private static bool IsLand(PlaytestCardInfo card) =>
        card.TypeLine.Split("//")[0].Contains("Land", StringComparison.Ordinal);
}
