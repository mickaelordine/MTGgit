using System.Windows;
using System.Windows.Media;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

public sealed class ColorIdentityThemeServiceTests
{
    [Fact]
    public void ApplyingAnIdentityWritesTheFiveThemeBrushes()
    {
        Sta.Run(() =>
        {
            var resources = new ResourceDictionary();
            var service = new ColorIdentityThemeService(resources);

            service.Apply(ColorIdentity.Parse("W,U"));

            var palette = IdentityPalette.For(ColorIdentity.Parse("W,U"));
            Assert.Equal(palette.Primary, ((SolidColorBrush)resources["ThemePrimaryBrush"]).Color);
            Assert.Equal(palette.Secondary, ((SolidColorBrush)resources["ThemeSecondaryBrush"]).Color);
            Assert.Equal(palette.Accent, ((SolidColorBrush)resources["ThemeAccentBrush"]).Color);
            Assert.Equal(palette.CardBorder, ((SolidColorBrush)resources["ThemeCardBorderBrush"]).Color);
            Assert.IsType<LinearGradientBrush>(resources["ThemeHeaderGradientBrush"]);
        });
    }

    [Fact]
    public void AccentIsAlsoPublishedAsAColorForGlowEffects()
    {
        Sta.Run(() =>
        {
            var resources = new ResourceDictionary();

            new ColorIdentityThemeService(resources).Apply(ColorIdentity.Parse("R"));

            Assert.Equal(IdentityPalette.For(ColorIdentity.Parse("R")).Accent, (Color)resources["ThemeAccentColor"]);
        });
    }

    [Fact]
    public void HeaderBrushPaintsEachPaletteColorAsASolidBand()
    {
        // Round 8 (R4): crisp bands with a short blend instead of one long gradient.
        Sta.Run(() =>
        {
            var resources = new ResourceDictionary();
            new ColorIdentityThemeService(resources).Apply(ColorIdentity.Parse("B,R,G"));

            var stops = ((LinearGradientBrush)resources["ThemeHeaderGradientBrush"]).GradientStops;

            var palette = IdentityPalette.For(ColorIdentity.Parse("B,R,G")).HeaderGradient;
            Assert.Equal(palette.SelectMany(color => new[] { color, color }), stops.Select(stop => stop.Color));
            Assert.Equal(0.0, stops.First().Offset);
            Assert.Equal(1.0, stops.Last().Offset);
            for (var band = 0; band < palette.Count; band++)
            {
                Assert.True(stops[(2 * band) + 1].Offset - stops[2 * band].Offset >= 0.8 / palette.Count, $"band {band} is solid for most of its width");
            }
        });
    }

    [Fact]
    public void ApplyingAnotherIdentityReplacesTheBrushes()
    {
        Sta.Run(() =>
        {
            var resources = new ResourceDictionary();
            var service = new ColorIdentityThemeService(resources);
            service.Apply(ColorIdentity.Parse("W,U"));

            service.Apply(ColorIdentity.Parse("B,R,G"));

            Assert.Equal(
                IdentityPalette.For(ColorIdentity.Parse("B,R,G")).Primary,
                ((SolidColorBrush)resources["ThemePrimaryBrush"]).Color);
            Assert.Equal(ColorIdentity.Parse("B,R,G"), service.CurrentIdentity);
        });
    }
}
