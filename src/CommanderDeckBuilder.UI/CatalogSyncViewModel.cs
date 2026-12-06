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

    /// \brief Creates the view model.
    /// \param sync The catalog synchronization service.
    public CatalogSyncViewModel(IScryfallSyncService sync)
    {
        ArgumentNullException.ThrowIfNull(sync);
        _sync = sync;
    }

    /// \brief Gets whether a sync is running.
    [ObservableProperty]
    private bool _isSyncing;

    /// \brief Gets the sync state shown in the footer.
    [ObservableProperty]
    private string? _statusMessage;

    /// \brief Checks Scryfall and downloads the catalog when missing or stale; never throws.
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
        finally
        {
            IsSyncing = false;
        }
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
