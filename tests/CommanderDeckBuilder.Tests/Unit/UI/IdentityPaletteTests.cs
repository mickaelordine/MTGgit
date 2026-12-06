using System.Windows.Media;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

public sealed class IdentityPaletteTests
{
    [Fact]
    public void AzoriusPaletteUsesWhiteAsPrimaryAndBlueAsSecondary()
    {
        var palette = IdentityPalette.For(ColorIdentity.Parse("U,W"));

        Assert.Equal(IdentityPalette.ManaColor('W'), palette.Primary);
        Assert.Equal(IdentityPalette.ManaColor('U'), palette.Secondary);
    }

    [Fact]
    public void JundHeaderGradientRunsThroughItsColorsInWubrgOrder()
    {
        var palette = IdentityPalette.For(ColorIdentity.Parse("G,R,B"));

        Assert.Equal(
            [IdentityPalette.ManaColor('B'), IdentityPalette.ManaColor('R'), IdentityPalette.ManaColor('G')],
            palette.HeaderGradient);
    }

    [Fact]
    public void MonoColorPaletteFadesFromADarkerShadeOfItsColor()
    {
        var palette = IdentityPalette.For(ColorIdentity.Parse("R"));
        var red = IdentityPalette.ManaColor('R');

        Assert.Equal(2, palette.HeaderGradient.Count);
        Assert.Equal(red, palette.HeaderGradient[1]);
        Assert.True(Brightness(palette.HeaderGradient[0]) < Brightness(red));
        Assert.True(Brightness(palette.Secondary) < Brightness(red));
    }

    [Fact]
    public void ColorlessPaletteIsGrey()
    {
        var palette = IdentityPalette.For(ColorIdentity.Parse(""));

        Assert.Equal(palette.Primary.R, palette.Primary.G);
        Assert.Equal(palette.Primary.G, palette.Primary.B);
        Assert.Equal(palette, IdentityPalette.For(ColorIdentity.Parse("C")));
    }

    [Fact]
    public void FiveColorGradientHasAllFiveColorsInWubrgOrder()
    {
        var palette = IdentityPalette.For(ColorIdentity.Parse("G,R,B,U,W"));

        Assert.Equal("WUBRG".Select(IdentityPalette.ManaColor).ToArray(), palette.HeaderGradient);
    }

    [Fact]
    public void EveryIdentityHasAPaletteWithAtLeastTwoGradientStops()
    {
        var palettes = ColorIdentityNameTests.AllIdentities().Select(IdentityPalette.For).ToArray();

        Assert.All(palettes, palette => Assert.True(palette.HeaderGradient.Count >= 2));
        Assert.Equal(32, palettes.Select(palette => string.Join('|', palette.HeaderGradient)).Distinct().Count());
    }

    private static int Brightness(Color color) => color.R + color.G + color.B;
}
