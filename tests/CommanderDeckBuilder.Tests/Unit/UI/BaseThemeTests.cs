using System.Windows;
using System.Windows.Media;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

public sealed class BaseThemeTests
{
    [Fact]
    public void TheDarkThemeIsAppliedByDefault()
    {
        Sta.Run(() =>
        {
            var resources = new ResourceDictionary();

            var service = new BaseThemeService(resources);

            Assert.Equal(BaseTheme.Dark, service.Current);
            Assert.True(Brightness(Background(resources)) < Brightness(Foreground(resources)));
        });
    }

    [Fact]
    public void SwitchingToLightMakesTheBackgroundLightAndTheTextDark()
    {
        Sta.Run(() =>
        {
            var resources = new ResourceDictionary();
            var service = new BaseThemeService(resources);

            service.Apply(BaseTheme.Light);

            Assert.Equal(BaseTheme.Light, service.Current);
            Assert.True(Brightness(Background(resources)) > Brightness(Foreground(resources)));
            Assert.All(BaseThemeService.ResourceKeys, key => Assert.IsType<SolidColorBrush>(resources[key]));
        });
    }

    [Fact]
    public void SwitchingTheBaseThemeKeepsTheCommanderIdentityBrushes()
    {
        Sta.Run(() =>
        {
            var resources = new ResourceDictionary();
            new ColorIdentityThemeService(resources).Apply(ColorIdentity.Parse("B,R,G"));
            var identityBrush = resources[ColorIdentityThemeService.PrimaryBrushKey];
            var service = new BaseThemeService(resources);

            service.Apply(BaseTheme.Light);

            Assert.Same(identityBrush, resources[ColorIdentityThemeService.PrimaryBrushKey]);
        });
    }

    [Fact]
    public void SwitchingBackToDarkRestoresTheDarkColors()
    {
        Sta.Run(() =>
        {
            var resources = new ResourceDictionary();
            var service = new BaseThemeService(resources);
            var dark = Background(resources).Color;

            service.Apply(BaseTheme.Light);
            service.Apply(BaseTheme.Dark);

            Assert.Equal(dark, Background(resources).Color);
        });
    }

    [Fact]
    public void SettingsStartOnTheDarkTheme()
    {
        var theme = new RecordingBaseThemeService();

        var settings = new SettingsViewModel(theme);

        Assert.False(settings.IsLightTheme);
    }

    [Fact]
    public void TheLightThemeToggleSwitchesTheBaseTheme()
    {
        var theme = new RecordingBaseThemeService();
        var settings = new SettingsViewModel(theme);

        settings.IsLightTheme = true;
        settings.IsLightTheme = false;

        Assert.Equal([BaseTheme.Light, BaseTheme.Dark], theme.Applied);
    }

    private static SolidColorBrush Background(ResourceDictionary resources) => (SolidColorBrush)resources[BaseThemeService.BackgroundBrushKey];

    private static SolidColorBrush Foreground(ResourceDictionary resources) => (SolidColorBrush)resources[BaseThemeService.ForegroundBrushKey];

    private static int Brightness(SolidColorBrush brush) => brush.Color.R + brush.Color.G + brush.Color.B;

    private sealed class RecordingBaseThemeService : IBaseThemeService
    {
        public List<BaseTheme> Applied { get; } = [];

        public BaseTheme Current => Applied.Count == 0 ? BaseTheme.Dark : Applied[^1];

        public void Apply(BaseTheme theme) => Applied.Add(theme);
    }
}
