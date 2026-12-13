using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Info section: the odds of mana screw, flood and the sweet spot, as on edhpowerlevel.com (round 13, slice 3).
/// \details Reference values computed independently with Python's math.comb for 36 lands in a 99-card library.
public sealed class LandDropOddsTests
{
    [Fact]
    public void AtMostAddsTheOddsOfZeroUpToKSuccesses()
    {
        Assert.Equal(0.201471, Hypergeometric.AtMost(99, 36, 7, 1), 6);
        Assert.Equal(1.0, Hypergeometric.AtMost(99, 36, 7, 7), 9);
        Assert.Equal(0.0, Hypergeometric.AtMost(99, 36, 7, -1), 9);
    }

    [Fact]
    public void ScrewIsMissingTheDropsBeforeReachingTheTargetLandsWithADrawOnTurnOne()
    {
        // Missing 2 or more drops before playing 3 lands = fewer than 3 lands in the first 4 turns: 7 + 4 = 11 cards.
        Assert.Equal(0.159678, LandDropOdds.ScrewChance(99, 36, missingDrops: 2, targetLands: 3), 6);
    }

    [Fact]
    public void FloodIsHavingTheExcessLandsInHandOnTheTurn()
    {
        // 2 or more excess lands on turn 3 = 5 or more lands in the first 3 turns: 7 + 3 = 10 cards.
        Assert.Equal(0.270027, LandDropOdds.FloodChance(99, 36, excessLands: 2, turn: 3), 6);
    }

    [Fact]
    public void TheSweetSpotIsNeitherScrewNorFlood()
    {
        var odds = LandDropOdds.Of(99, 36, missingDrops: 2, targetLands: 3, excessLands: 2, floodTurn: 3);

        Assert.Equal(0.570295, odds.SweetSpot, 6);
        Assert.Equal(1.0, odds.Screw + odds.Flood + odds.SweetSpot, 9);
    }

    [Fact]
    public void AnEmptyLibraryHasNoOdds()
    {
        var odds = LandDropOdds.Of(0, 0, 2, 3, 2, 3);

        Assert.Equal((0.0, 0.0, 0.0), (odds.Screw, odds.Flood, odds.SweetSpot));
    }

    // ---- verification ----

    [Fact]
    public void ALibraryWithoutLandsIsAlwaysScrewedAndAllLandsAlwaysFlooded()
    {
        Assert.Equal(1.0, LandDropOdds.ScrewChance(60, 0, 1, 1), 9);
        Assert.Equal(1.0, LandDropOdds.FloodChance(60, 60, 1, 1), 9);
    }

    [Fact]
    public void MoreCardsThanTheLibraryAreCappedAtTheLibrary()
    {
        Assert.Equal(0.0, LandDropOdds.ScrewChance(10, 5, 4, 5), 9);
    }
}
