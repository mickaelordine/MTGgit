namespace CommanderDeckBuilder.Core;

/// \brief A newer release of the app that can be installed.
/// \param Version Its version (e.g. "1.3.0").
public sealed record AppUpdate(string Version);

/// \brief Finds, downloads and installs newer releases of the app.
public interface IAppUpdateService
{
    /// \brief Gets whether the app runs from an installation that can update (false for a development run).
    bool IsInstalled { get; }

    /// \brief Gets the version of the running app.
    string CurrentVersion { get; }

    /// \brief Looks for a newer release.
    /// \param cancellationToken Cancels the lookup.
    /// \return The newer release, or null when the app is up to date (or not installed).
    Task<AppUpdate?> CheckAsync(CancellationToken cancellationToken = default);

    /// \brief Downloads a release found by CheckAsync.
    /// \param update The release.
    /// \param progress Receives the download progress, 0–100.
    /// \param cancellationToken Cancels the download.
    Task DownloadAsync(AppUpdate update, IProgress<int>? progress = null, CancellationToken cancellationToken = default);

    /// \brief Closes the app, installs a downloaded release and starts it.
    /// \param update The downloaded release.
    void ApplyAndRestart(AppUpdate update);
}
