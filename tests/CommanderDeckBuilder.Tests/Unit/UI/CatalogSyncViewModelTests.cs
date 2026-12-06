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
            Assert.Same(provider.GetRequiredService<CatalogSyncViewModel>(), provider.GetRequiredService<MainWindowViewModel>().CatalogSync);
        });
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
