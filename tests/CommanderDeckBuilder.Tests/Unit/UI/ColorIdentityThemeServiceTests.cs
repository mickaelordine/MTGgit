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
    public void HeaderGradientBrushCarriesThePaletteStops()
    {
        Sta.Run(() =>
        {
            var resources = new ResourceDictionary();
            new ColorIdentityThemeService(resources).Apply(ColorIdentity.Parse("B,R,G"));

            var gradient = (LinearGradientBrush)resources["ThemeHeaderGradientBrush"];

            Assert.Equal(
                IdentityPalette.For(ColorIdentity.Parse("B,R,G")).HeaderGradient,
                gradient.GradientStops.Select(stop => stop.Color).ToArray());
            Assert.Equal(0.0, gradient.GradientStops.First().Offset);
            Assert.Equal(1.0, gradient.GradientStops.Last().Offset);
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
