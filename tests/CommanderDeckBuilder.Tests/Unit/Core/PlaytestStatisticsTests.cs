using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Opening-hand statistics: hypergeometric odds and simulated hands (#21 step 8).
public sealed class PlaytestStatisticsTests
{
    // Suite: hypergeometric odds
    [Fact]
    public void FourCopiesInSixtyCardsAreInTheOpeningHandAboutFortyPercentOfTheTime()
    {
        Assert.Equal(0.399, Hypergeometric.AtLeastOne(deckSize: 60, copies: 4, cardsSeen: 7), precision: 3);
    }

    [Fact]
    public void ByTurnTOnThePlayYouHaveSeenSixCardsPlusT()
    {
        Assert.Equal(
            Hypergeometric.AtLeastOne(60, 4, cardsSeen: 9),
            Hypergeometric.AtLeastOneByTurn(deckSize: 60, copies: 4, turn: 3, onThePlay: true));
    }

    // verification
    [Fact]
    public void OnTheDrawYouHaveSeenOneCardMore()
    {
        Assert.Equal(
            Hypergeometric.AtLeastOne(60, 4, cardsSeen: 10),
            Hypergeometric.AtLeastOneByTurn(60, 4, turn: 3, onThePlay: false));
    }

    [Fact]
    public void NoCopiesNeverShowUpAndTooManyAlwaysDo()
    {
        Assert.Equal(0, Hypergeometric.AtLeastOne(60, copies: 0, cardsSeen: 7));
        Assert.Equal(1, Hypergeometric.AtLeastOne(60, copies: 54, cardsSeen: 7), precision: 12);
        Assert.Equal(1, Hypergeometric.AtLeastOne(99, copies: 1, cardsSeen: 99), precision: 12);
    }

    // Suite: simulated opening hands
    [Fact]
    public void SimulatedHandsCountTheLandsInEachHand()
    {
        var lands = Enumerable.Range(1, 60).Select(number => PlaytestCards.Card($"Forest {number}", "Basic Land — Forest"));

        var statistics = OpeningHandStatistics.Simulate(lands, hands: 50, seed: 1);

        Assert.Equal(50, statistics.LandCounts[7]);
        Assert.Equal(50, statistics.LandCounts.Sum());
        Assert.Equal(8, statistics.LandCounts.Length);
    }

    [Fact]
    public void TheShareOfHandsWithTwoToFourLandsIsCloseToTheOdds()
    {
        var statistics = OpeningHandStatistics.Simulate(TwentyFourLandsInSixty(), seed: 7);

        Assert.Equal(1000, statistics.Hands);
        Assert.InRange(statistics.ShareWithTwoToFourLands, 0.72, 0.84); // the exact odds for 24 lands in 60 are about 0.78
    }

    // verification
    [Fact]
    public void TheSameSeedGivesTheSameStatistics()
    {
        Assert.Equal(
            OpeningHandStatistics.Simulate(TwentyFourLandsInSixty(), seed: 3).LandCounts,
            OpeningHandStatistics.Simulate(TwentyFourLandsInSixty(), seed: 3).LandCounts);
    }

    [Fact]
    public void ADoubleFacedCardCountsAsALandOnlyWhenItsFrontIsALand()
    {
        var cards = new[]
        {
            PlaytestCards.Card("Spikefield Hazard", "Instant // Land"),
            PlaytestCards.Card("Hengegate Pathway", "Land // Land"),
        }.Concat(Enumerable.Range(1, 5).Select(number => PlaytestCards.Card($"Spell {number}", "Sorcery")));

        var statistics = OpeningHandStatistics.Simulate(cards, hands: 10, seed: 1);

        Assert.Equal(10, statistics.LandCounts[1]);
    }

    private static IEnumerable<PlaytestCardInfo> TwentyFourLandsInSixty() =>
        Enumerable.Range(1, 24).Select(number => PlaytestCards.Card($"Island {number}", "Basic Land — Island"))
            .Concat(Enumerable.Range(1, 36).Select(number => PlaytestCards.Card($"Spell {number}", "Instant")));
}
