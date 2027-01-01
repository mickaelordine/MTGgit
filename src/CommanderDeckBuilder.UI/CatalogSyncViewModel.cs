using System.Globalization;
using CommanderDeckBuilder.Data;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CommanderDeckBuilder.UI;

/// \brief Runs the Scryfall catalog sync in the background at startup and reports its state in the footer.
public sealed partial class CatalogSyncViewModel : ObservableObject
{
    /// \brief Cards between two progress messages, so a full import does not flood the UI with updates.
    private const long ProgressStep = 1_000;

    private readonly IScryfallSyncService _sync;
    private readonly IReadOnlyList<IBackgroundDownload> _downloads;

    /// \brief Creates the view model.
    /// \param sync The catalog synchronization service.
    /// \param downloads The other data to bring up to date after the catalog.
    public CatalogSyncViewModel(IScryfallSyncService sync, IEnumerable<IBackgroundDownload>? downloads = null)
    {
        ArgumentNullException.ThrowIfNull(sync);
        _sync = sync;
        _downloads = downloads?.ToArray() ?? [];
    }

    /// \brief Gets whether a sync is running.
    [ObservableProperty]
    private bool _isSyncing;

    /// \brief Gets the sync state shown in the footer.
    [ObservableProperty]
    private string? _statusMessage;

    /// \brief Checks Scryfall and downloads the catalog when missing or stale, then the other data; never throws.
    /// \return A task that completes when the sync has finished or failed.
    public async Task StartAsync()
    {
        IsSyncing = true;
        StatusMessage = "Checking Scryfall for card updates…";
        try
        {
            // Task.Run keeps the synchronous parsing and SQLite import work off the UI thread.
            var result = await Task.Run(() => _sync.SynchronizeAsync(new ImportProgress(this)));
            StatusMessage = result.Downloaded ? "Card database updated." : "Card database up to date.";
        }
        catch (Exception exception)
        {
            StatusMessage = $"Card database sync failed: {exception.Message}";
        }

        await DownloadTheRestAsync();
        IsSyncing = false;
    }

    /// \brief Brings the other data up to date; the footer keeps the catalog's outcome and adds what failed.
    private async Task DownloadTheRestAsync()
    {
        var outcome = StatusMessage;
        foreach (var download in _downloads)
        {
            StatusMessage = $"Updating {download.Name}…";
            try
            {
                await Task.Run(() => download.DownloadAsync());
            }
            catch (Exception exception)
            {
                outcome += $" {download.Name} not updated: {exception.Message}";
            }
        }

        StatusMessage = outcome;
    }

    /// \brief Turns import progress into footer messages (WPF marshals scalar property changes to the UI thread).
    private sealed class ImportProgress(CatalogSyncViewModel owner) : IProgress<SyncProgress>
    {
        public void Report(SyncProgress value)
        {
            if (value.CardsProcessed % ProgressStep == 0)
            {
                owner.StatusMessage = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Downloading Scryfall cards… {value.CardsProcessed:N0} cards");
            }
        }
    }
}
