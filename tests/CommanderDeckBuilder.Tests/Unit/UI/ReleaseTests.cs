using System.IO;
using System.Text.Json;
using System.Xml.Linq;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Versioned, packaged releases: the app has a version, `just pack` and the tag workflow publish and pack it with
/// Velopack (#25, slice 3).
public sealed class ReleaseTests
{
    // Suite: version
    [Fact]
    public void TheAppCarriesTheVersionOfTheBuildProps()
    {
        var props = XDocument.Load(XamlFiles.Path("Directory.Build.props"));
        var version = Version.Parse(props.Descendants("Version").Single().Value);

        var app = typeof(App).Assembly.GetName().Version!;

        Assert.Equal(version, new Version(app.Major, app.Minor, app.Build));
    }

    // Suite: packing
    [Fact]
    public void VpkIsALocalTool()
    {
        using var manifest = JsonDocument.Parse(File.ReadAllText(XamlFiles.Path("dotnet-tools.json")));

        Assert.True(manifest.RootElement.GetProperty("tools").TryGetProperty("vpk", out _));
    }

    [Fact]
    public void JustPackPublishesASelfContainedExeAndPacksIt()
    {
        var recipe = Recipe("pack");

        Assert.Contains("dotnet publish", recipe);
        Assert.Contains("--self-contained", recipe);
        Assert.Contains("-r win-x64", recipe);
        Assert.Contains("vpk pack", recipe);
        Assert.Contains("--icon", recipe);
    }

    // Suite: release workflow
    [Fact]
    public void ATagReleasesAfterTheUnitTests()
    {
        var workflow = File.ReadAllText(XamlFiles.Path(".github/workflows/release.yml"));

        Assert.Contains("tags:", workflow);
        Assert.Contains("'v*'", workflow);
        Assert.Contains("contents: write", workflow);
        var tests = workflow.IndexOf("dotnet test", StringComparison.Ordinal);
        var pack = workflow.IndexOf("just pack", StringComparison.Ordinal);
        var upload = workflow.IndexOf("vpk upload github", StringComparison.Ordinal);
        Assert.True(tests >= 0 && tests < pack && pack < upload);
    }

    private static string Recipe(string name)
    {
        var lines = File.ReadAllLines(XamlFiles.Path("justfile"));
        var start = Array.FindIndex(lines, line => line.StartsWith(name, StringComparison.Ordinal) && line.Contains(':'));
        Assert.True(start >= 0, $"no '{name}' recipe");
        return string.Join("\n", lines.Skip(start + 1).TakeWhile(line => line.StartsWith(' ')));
    }
}
