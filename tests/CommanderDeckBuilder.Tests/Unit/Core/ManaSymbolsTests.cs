using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief The colored mana symbols of a mana cost, for the Info color wheel and curve (round 13, slice 1).
public sealed class ManaSymbolsTests
{
    [Fact]
    public void EachColoredSymbolIsOnePipOfItsColor()
    {
        var pips = ManaSymbols.Parse("{3}{G}{G}{W}");

        Assert.Equal((1.0, 0.0, 0.0, 0.0, 2.0), (pips['W'], pips['U'], pips['B'], pips['R'], pips['G']));
        Assert.Equal(['W', 'G'], pips.Colors);
    }

    [Fact]
    public void AHybridSymbolSharesOnePipAmongItsColors()
    {
        var pips = ManaSymbols.Parse("{W/U}{W/U}");

        Assert.Equal((1.0, 1.0), (pips['W'], pips['U']));
        Assert.Equal(['W', 'U'], pips.Colors);
    }

    [Theory]
    [InlineData("{G/P}")]
    [InlineData("{2/G}")]
    public void PhyrexianAndTwoOrColorSymbolsAreOnePipOfTheirColor(string cost)
    {
        Assert.Equal(1.0, ManaSymbols.Parse(cost)['G']);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("{X}{C}{2}")]
    public void GenericColorlessAndXSymbolsAreNoColoredPip(string? cost)
    {
        var pips = ManaSymbols.Parse(cost);

        Assert.Empty(pips.Colors);
        Assert.Equal(0.0, pips.Total);
    }

    [Fact]
    public void BothHalvesOfASplitCostCount()
    {
        var pips = ManaSymbols.Parse("{1}{R} // {2}{U}");

        Assert.Equal(['U', 'R'], pips.Colors);
        Assert.Equal(2.0, pips.Total);
    }
}
