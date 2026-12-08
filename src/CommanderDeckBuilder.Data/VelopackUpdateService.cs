using System.Reflection;
using CommanderDeckBuilder.Core;
using Velopack;
using Velopack.Sources;

namespace CommanderDeckBuilder.Data;

/// \brief Updates the app from its GitHub Releases with Velopack (the releases are made by .github/workflows/release.yml).
public sealed class VelopackUpdateService : IAppUpdateService
{
    /// \brief The repository whose releases are the update feed (public: no token needed).
    public const string RepositoryUrl = "https://github.com/mickaelordine/MTGgit";

    private readonly Lazy<UpdateManager?> _manager = new(CreateManager);
    private readonly Dictionary<string, UpdateInfo> _found = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public bool IsInstalled => _manager.Value?.IsInstalled ?? false;

    /// <inheritdoc />
    public string CurrentVersion =>
        IsInstalled && _manager.Value!.CurrentVersion is { } installed
            ? installed.ToString()
            : AssemblyVersion();

    /// <inheritdoc />
    public async Task<AppUpdate?> CheckAsync(CancellationToken cancellationToken = default)
    {
        if (!IsInstalled)
        {
            return null;
        }

        var info = await _manager.Value!.CheckForUpdatesAsync().WaitAsync(cancellationToken);
        if (info is null)
        {
            return null;
        }

        var update = new AppUpdate(info.TargetFullRelease.Version.ToString());
        _found[update.Version] = info;
        return update;
    }

    /// <inheritdoc />
    public Task DownloadAsync(AppUpdate update, IProgress<int>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);
        return _manager.Value!.DownloadUpdatesAsync(Found(update), percent => progress?.Report(percent), cancellationToken);
    }

    /// <inheritdoc />
    public void ApplyAndRestart(AppUpdate update)
    {
        ArgumentNullException.ThrowIfNull(update);
        _manager.Value!.ApplyUpdatesAndRestart(Found(update).TargetFullRelease);
    }

    private UpdateInfo Found(AppUpdate update) =>
        _found.TryGetValue(update.Version, out var info)
            ? info
            : throw new InvalidOperationException($"Version {update.Version} was not found by CheckAsync.");

    /// \brief The Velopack manager, or null when Velopack cannot locate an installation (e.g. in tests).
    private static UpdateManager? CreateManager()
    {
        try
        {
            return new UpdateManager(new GithubSource(RepositoryUrl, null, false, null), null, null);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// \brief The version the app was built with (development runs), without the build metadata.
    private static string AssemblyVersion()
    {
        var version = (Assembly.GetEntryAssembly() ?? typeof(VelopackUpdateService).Assembly)
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        return version.Split('+')[0];
    }
}
