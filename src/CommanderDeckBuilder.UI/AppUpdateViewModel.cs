using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief Offers a newer release of the app: a background check at startup, then a banner whose Update button downloads
/// it (with progress) and restarts into it. A development run or an offline check offers nothing and never fails.
public sealed partial class AppUpdateViewModel : ObservableObject
{
    private readonly IAppUpdateService _updates;
    private AppUpdate? _available;

    /// \brief Creates the view model.
    /// \param updates Finds and installs the releases.
    public AppUpdateViewModel(IAppUpdateService updates)
    {
        ArgumentNullException.ThrowIfNull(updates);
        _updates = updates;
    }

    /// \brief Gets the running version, as shown in the footer (e.g. "v1.2.0").
    public string CurrentVersionText => $"v{_updates.CurrentVersion}";

    /// \brief Gets whether a newer release can be installed (the banner shows).
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UpdateCommand))]
    private bool _isUpdateAvailable;

    /// \brief Gets the version of the newer release, or null.
    [ObservableProperty]
    private string? _availableVersion;

    /// \brief Gets whether the newer release is being downloaded.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(UpdateCommand))]
    private bool _isDownloading;

    /// \brief Gets the download progress, 0–100.
    [ObservableProperty]
    private int _downloadProgress;

    /// \brief Gets what went wrong with the last update, or null.
    [ObservableProperty]
    private string? _statusMessage;

    /// \brief Looks for a newer release (installed apps only); never throws.
    /// \return A task that completes when the check has finished or failed.
    public async Task CheckAsync()
    {
        if (!_updates.IsInstalled)
        {
            return;
        }

        try
        {
            _available = await _updates.CheckAsync();
        }
        catch (Exception)
        {
            // Offline or GitHub unreachable: the app works as it is, the next start checks again.
            _available = null;
        }

        AvailableVersion = _available?.Version;
        IsUpdateAvailable = _available is not null;
    }

    private bool CanUpdate() => IsUpdateAvailable && !IsDownloading;

    /// \brief Downloads the newer release, then closes the app, installs it and starts it.
    [RelayCommand(CanExecute = nameof(CanUpdate))]
    private async Task UpdateAsync()
    {
        if (_available is not { } update)
        {
            return;
        }

        IsDownloading = true;
        StatusMessage = null;
        try
        {
            await _updates.DownloadAsync(update, new Progress(this));
            DownloadProgress = 100;
        }
        catch (Exception exception)
        {
            StatusMessage = $"The update could not be downloaded: {exception.Message}";
            return;
        }
        finally
        {
            IsDownloading = false;
        }

        _updates.ApplyAndRestart(update);
    }

    /// \brief Turns download progress into the progress bar (WPF marshals scalar property changes to the UI thread).
    private sealed class Progress(AppUpdateViewModel owner) : IProgress<int>
    {
        public void Report(int value) => owner.DownloadProgress = value;
    }
}
