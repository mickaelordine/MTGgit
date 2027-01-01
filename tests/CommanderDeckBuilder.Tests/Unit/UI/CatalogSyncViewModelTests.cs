using System.Net.Http;
using System.Xml.Linq;
using CommanderDeckBuilder.Data;
using CommanderDeckBuilder.UI;
using Microsoft.Extensions.DependencyInjection;

namespace CommanderDeckBuilder.Tests;

public sealed class CatalogSyncViewModelTests
{
    [Fact]
    public void WhileCheckingScryfallTheFooterSaysSo()
    {
        var sync = new FakeSyncService();
        var viewModel = new CatalogSyncViewModel(sync);

        var running = viewModel.StartAsync();

        Assert.False(running.IsCompleted);
        Assert.True(viewModel.IsSyncing);
        Assert.Equal("Checking Scryfall for card updates…", viewModel.StatusMessage);
        sync.Finish(new SyncResult(Downloaded: false));
    }

    [Fact]
    public async Task AnUpToDateCatalogSaysSoInTheFooter()
    {
        var sync = new FakeSyncService();
        var viewModel = new CatalogSyncViewModel(sync);

        var running = viewModel.StartAsync();
        sync.Finish(new SyncResult(Downloaded: false));
        await running;

        Assert.False(viewModel.IsSyncing);
        Assert.Equal("Card database up to date.", viewModel.StatusMessage);
        Assert.Equal(1, sync.Calls);
    }

    [Fact]
    public async Task ADownloadShowsTheCardsImportedSoFarAndThenUpdated()
    {
        var sync = new FakeSyncService();
        var viewModel = new CatalogSyncViewModel(sync);

        var running = viewModel.StartAsync();
        await sync.Started;
        sync.Progress!.Report(new SyncProgress(25_000, null));
        Assert.Equal("Downloading Scryfall cards… 25,000 cards", viewModel.StatusMessage);
        sync.Progress.Report(new SyncProgress(25_001, null));
        Assert.Equal("Downloading Scryfall cards… 25,000 cards", viewModel.StatusMessage);

        sync.Finish(new SyncResult(Downloaded: true));
        await running;

        Assert.False(viewModel.IsSyncing);
        Assert.Equal("Card database updated.", viewModel.StatusMessage);
    }

    [Fact]
    public async Task AFailedSyncShowsTheReasonWithoutCrashing()
    {
        var sync = new FakeSyncService();
        var viewModel = new CatalogSyncViewModel(sync);

        var running = viewModel.StartAsync();
        sync.Fail(new HttpRequestException("No such host is known."));
        await running;

        Assert.False(viewModel.IsSyncing);
        Assert.Equal("Card database sync failed: No such host is known.", viewModel.StatusMessage);
    }

    [Fact]
    public async Task TheOtherDataIsDownloadedAfterTheCatalogAndAFailureDoesNotStopTheRest()
    {
        var sync = new FakeSyncService();
        var failing = new FakeDownload("Scryfall tags") { Failure = new HttpRequestException("offline") };
        var working = new FakeDownload("ScryLens data");
        var viewModel = new CatalogSyncViewModel(sync, [failing, working]);

        var running = viewModel.StartAsync();
        await sync.Started;
        Assert.Equal((0, 0), (failing.Calls, working.Calls));
        sync.Finish(new SyncResult(Downloaded: false));
        await running;

        Assert.Equal((1, 1), (failing.Calls, working.Calls));
        Assert.False(viewModel.IsSyncing);
        Assert.Equal("Card database up to date. Scryfall tags not updated: offline", viewModel.StatusMessage);
    }

    [Fact]
    public async Task TheOtherDataIsDownloadedEvenWhenTheCatalogFails()
    {
        var sync = new FakeSyncService();
        var download = new FakeDownload("ScryLens data");
        var viewModel = new CatalogSyncViewModel(sync, [download]);

        var running = viewModel.StartAsync();
        sync.Fail(new HttpRequestException("down"));
        await running;

        Assert.Equal(1, download.Calls);
        Assert.Equal("Card database sync failed: down", viewModel.StatusMessage);
    }

    [Fact]
    public void TheAppDownloadsTheTagsAndNothingForScryLens()
    {
        Sta.Run(() =>
        {
            using var provider = AppHost.CreateServiceProvider();

            Assert.Equal(["Scryfall tags"], provider.GetServices<IBackgroundDownload>().Select(download => download.Name));
        });
    }

    [Fact]
    public void TheFooterShowsTheSyncStatus()
    {
        var window = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/MainWindow.xaml"));

        Assert.Contains(window.Descendants(), element => element.Name.LocalName == "TextBlock"
            && (string?)element.Attribute("Text") == "{Binding CatalogSync.StatusMessage}");
    }

    [Fact]
    public void TheMainWindowAndTheStartupShareOneSyncViewModel()
    {
        Sta.Run(() =>
        {
            using var provider = AppHost.CreateServiceProvider();

            Assert.IsType<ScryfallSyncService>(provider.GetRequiredService<IScryfallSyncService>());
            Assert.Same(provider.GetRequiredService<CatalogSyncViewModel>(), provider.GetRequiredService<ShellViewModel>().CatalogSync);
        });
    }

    private sealed class FakeDownload(string name) : IBackgroundDownload
    {
        public string Name => name;

        public int Calls { get; private set; }

        public Exception? Failure { get; init; }

        public Task DownloadAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
        }
    }

    private sealed class FakeSyncService : IScryfallSyncService
    {
        private readonly TaskCompletionSource<SyncResult> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Started => _started.Task;

        public int Calls { get; private set; }

        public IProgress<SyncProgress>? Progress { get; private set; }

        public Task<SyncResult> SynchronizeAsync(IProgress<SyncProgress>? progress = null, CancellationToken cancellationToken = default)
        {
            Calls++;
            Progress = progress;
            _started.TrySetResult();
            return _result.Task;
        }

        public void Finish(SyncResult result) => _result.SetResult(result);

        public void Fail(Exception exception) => _result.SetException(exception);
    }
}
