using System.IO;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using CommanderDeckBuilder.UI;
using Microsoft.Extensions.DependencyInjection;

namespace CommanderDeckBuilder.Tests;

public sealed class MainWindowXamlTests
{
    private static readonly string[] ThemeKeys =
    [
        "ThemePrimaryBrush",
        "ThemeSecondaryBrush",
        "ThemeAccentBrush",
        "ThemeHeaderGradientBrush",
        "ThemeCardBorderBrush",
    ];

    [Fact]
    public void BaseThemeDefinesColorlessDefaultsForEveryIdentityKey()
    {
        var keys = Keys(Load("src/CommanderDeckBuilder.UI/Themes/BaseTheme.xaml"));

        Assert.All(ThemeKeys, key => Assert.Contains(key, keys));
    }

    [Fact]
    public void MainWindowReadsEveryIdentityBrushThroughDynamicResource()
    {
        var xaml = ViewsXaml();

        Assert.All(ThemeKeys, key => Assert.Contains($"{{DynamicResource {key}}}", xaml));
        Assert.DoesNotMatch(new Regex(@"\{StaticResource Theme"), xaml);
    }

    [Fact]
    public void MainWindowHasNoHardcodedColorsOtherThanTheViolationDot()
    {
        var xaml = ViewsXaml();

        var colors = Regex.Matches(xaml, "\"#[0-9A-Fa-f]{6,8}\"").Select(match => match.Value).Distinct();

        Assert.All(colors, color => Assert.Equal("\"#FF3B30\"", color));
    }

    [Fact]
    public void ServiceProviderWiresTheThemeServiceAndTheDeckSession()
    {
        Sta.Run(() =>
        {
            using var provider = AppHost.CreateServiceProvider();

            Assert.IsType<ColorIdentityThemeService>(provider.GetRequiredService<IColorIdentityThemeService>());
            Assert.Same(provider.GetRequiredService<DeckSession>(), provider.GetRequiredService<DeckSession>());
        });
    }

    /// \brief The window and every page/style file, read as one text.
    private static string ViewsXaml() => string.Concat(
        new[] { "MainWindow.xaml", "DeckBuilderView.xaml", "HomeView.xaml", "PlaytestView.xaml", "Themes/Controls.xaml" }
            .Select(file => File.ReadAllText(XamlFiles.Path($"src/CommanderDeckBuilder.UI/{file}"))));

    private static XDocument Load(string relativePath) => XDocument.Load(XamlFiles.Path(relativePath));

    private static string[] Keys(XDocument document) => document.Descendants()
        .Attributes()
        .Where(attribute => attribute.Name.LocalName == "Key")
        .Select(attribute => attribute.Value)
        .ToArray();
}

internal static class XamlFiles
{
    public static string Path(string relativePath)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(System.IO.Path.Combine(directory.FullName, ".gitignore")))
        {
            directory = directory.Parent;
        }

        return System.IO.Path.Combine(directory!.FullName, relativePath.Replace('/', System.IO.Path.DirectorySeparatorChar));
    }
}
