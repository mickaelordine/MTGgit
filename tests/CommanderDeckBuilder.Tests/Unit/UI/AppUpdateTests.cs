using System.IO;
using System.Net.Http;
using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;
using CommanderDeckBuilder.UI;
using Microsoft.Extensions.DependencyInjection;

namespace CommanderDeckBuilder.Tests;

/// \brief Updating from inside the app: a background check at startup, a banner with the new version, download with
/// progress, restart into it (#25, slice 4).
public sealed class AppUpdateTests
{
    // Suite: update view model
    [Fact]
    public async Task ANewerReleaseIsOffered()
    {
        var updates = new FakeAppUpdateService { Available = new AppUpdate("1.3.0") };
        var banner = new AppUpdateViewModel(updates);

        await banner.CheckAsync();

        Assert.True(banner.IsUpdateAvailable);
        Assert.Equal("1.3.0", banner.AvailableVersion);
    }

    [Fact]
    public async Task WithoutANewerReleaseNothingIsOffered()
    {
        var banner = new AppUpdateViewModel(new FakeAppUpdateService());

        await banner.CheckAsync();

        Assert.False(banner.IsUpdateAvailable);
    }

    [Fact]
    public async Task AFailedCheckOffersNothingAndNeverThrows()
    {
        var banner = new AppUpdateViewModel(new FakeAppUpdateService { CheckFails = true });

        await banner.CheckAsync();

        Assert.False(banner.IsUpdateAvailable);
    }

    [Fact]
    public async Task UpdatingDownloadsWithProgressThenRestartsIntoTheNewVersion()
    {
        var updates = new FakeAppUpdateService { Available = new AppUpdate("1.3.0") };
        var banner = new AppUpdateViewModel(updates);
        await banner.CheckAsync();

        await banner.UpdateCommand.ExecuteAsync(null);

        Assert.Equal(100, banner.DownloadProgress);
        Assert.Equal([new AppUpdate("1.3.0")], updates.Downloaded);
        Assert.Equal([new AppUpdate("1.3.0")], updates.Applied);
    }

    [Fact]
    public async Task AFailedDownloadSaysSoAndDoesNotRestart()
    {
        var updates = new FakeAppUpdateService { Available = new AppUpdate("1.3.0"), DownloadFails = true };
        var banner = new AppUpdateViewModel(updates);
        await banner.CheckAsync();

        await banner.UpdateCommand.ExecuteAsync(null);

        Assert.Empty(updates.Applied);
        Assert.StartsWith("The update could not be downloaded", banner.StatusMessage);
        Assert.False(banner.IsDownloading);
    }

    [Fact]
    public void TheCurrentVersionIsShown()
    {
        var banner = new AppUpdateViewModel(new FakeAppUpdateService { CurrentVersion = "1.2.0" });

        Assert.Equal("v1.2.0", banner.CurrentVersionText);
    }

    // verification
    [Fact]
    public async Task ADevelopmentRunDoesNotCheck()
    {
        var updates = new FakeAppUpdateService { IsInstalled = false, Available = new AppUpdate("9.9.9") };
        var banner = new AppUpdateViewModel(updates);

        await banner.CheckAsync();

        Assert.False(banner.IsUpdateAvailable);
        Assert.Equal(0, updates.Checks);
    }

    // Suite: composition
    [Fact]
    public void VelopackRunsFirstInMain()
    {
        var program = File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/Program.cs"));
        var project = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/CommanderDeckBuilder.UI.csproj"));
        var main = program[program.IndexOf("static void Main", StringComparison.Ordinal)..];
        var body = main[(main.IndexOf('{') + 1)..].TrimStart();

        Assert.StartsWith("VelopackApp.Build()", body);
        Assert.Equal("CommanderDeckBuilder.UI.Program", project.Descendants("StartupObject").Single().Value);
    }

    [Fact]
    public void TheAppUpdatesFromGitHubReleases()
    {
        using var provider = AppHost.CreateServiceProvider();

        Assert.IsType<VelopackUpdateService>(provider.GetRequiredService<IAppUpdateService>());
        Assert.Same(provider.GetRequiredService<AppUpdateViewModel>(), provider.GetRequiredService<ShellViewModel>().Updates);
    }

    [Fact]
    public async Task ANotInstalledAppFindsNoUpdate()
    {
        var updates = new VelopackUpdateService();

        Assert.False(updates.IsInstalled);
        Assert.Null(await updates.CheckAsync());
    }

    // Suite: the view
    [Fact]
    public void TheWindowShowsTheUpdateBannerAndTheVersion()
    {
        var window = File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/MainWindow.xaml"));

        Assert.Contains("{Binding Updates.IsUpdateAvailable", window);
        Assert.Contains("{Binding Updates.UpdateCommand}", window);
        Assert.Contains("{Binding Updates.CurrentVersionText}", window);
    }
}

/// \brief An update service with scripted answers.
internal sealed class FakeAppUpdateService : IAppUpdateService
{
    public bool IsInstalled { get; set; } = true;

    public string CurrentVersion { get; set; } = "1.0.0";

    public AppUpdate? Available { get; set; }

    public bool CheckFails { get; set; }

    public bool DownloadFails { get; set; }

    public int Checks { get; private set; }

    public List<AppUpdate> Downloaded { get; } = [];

    public List<AppUpdate> Applied { get; } = [];

    public Task<AppUpdate?> CheckAsync(CancellationToken cancellationToken = default)
    {
        Checks++;
        return CheckFails ? Task.FromException<AppUpdate?>(new HttpRequestException("offline")) : Task.FromResult(Available);
    }

    public Task DownloadAsync(AppUpdate update, IProgress<int>? progress = null, CancellationToken cancellationToken = default)
    {
        if (DownloadFails)
        {
            return Task.FromException(new HttpRequestException("offline"));
        }

        progress?.Report(50);
        progress?.Report(100);
        Downloaded.Add(update);
        return Task.CompletedTask;
    }

    public void ApplyAndRestart(AppUpdate update) => Applied.Add(update);
}
