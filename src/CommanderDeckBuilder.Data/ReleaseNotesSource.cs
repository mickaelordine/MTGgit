using System.Text.Json;
using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Data;

/// \brief Reads the release notes (JSON, see ReleaseNotes/README.md).
public static class ReleaseNotesJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// \brief Parses the notes.
    /// \param json The JSON text.
    /// \return The notes in the file's order (newest first).
    /// \exception FormatException The text is not valid (bad JSON, a release without version or changes).
    public static IReadOnlyList<ReleaseNote> Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        NotesFile? file;
        try
        {
            file = JsonSerializer.Deserialize<NotesFile>(json, Options);
        }
        catch (JsonException exception)
        {
            throw new FormatException($"The release notes are not valid JSON: {exception.Message}", exception);
        }

        return (file?.Releases ?? []).Select((release, index) =>
            string.IsNullOrWhiteSpace(release.Version) || release.Changes is not { Length: > 0 } changes
                ? throw new FormatException($"The release notes are not valid: release {index + 1} needs a \"version\" and \"changes\".")
                : new ReleaseNote(release.Version.Trim(), changes))
            .ToArray();
    }

    private sealed record NotesFile(ReleaseEntry[]? Releases);

    private sealed record ReleaseEntry(string? Version, string[]? Changes);
}

/// \brief The release notes compiled into the app: every release carries the notes of the repository.
public sealed class EmbeddedReleaseNotesSource : IReleaseNotesSource
{
    /// \brief The manifest name of the embedded notes.
    internal const string ResourceName = "CommanderDeckBuilder.Data.ReleaseNotes.release-notes.json";

    /// <inheritdoc />
    public async Task<IReadOnlyList<ReleaseNote>> LoadAsync(CancellationToken cancellationToken = default)
    {
        await using var stream = typeof(EmbeddedReleaseNotesSource).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The release notes ({ResourceName}) are missing from the app.");
        using var reader = new StreamReader(stream);
        return ReleaseNotesJson.Parse(await reader.ReadToEndAsync(cancellationToken));
    }
}

/// \brief Keeps the last version whose notes were seen in a text file of the local storage root.
public sealed class FileWhatsNewStore : IWhatsNewStore
{
    private readonly string _file;

    /// \brief Creates the store.
    /// \param paths The local storage paths.
    public FileWhatsNewStore(LocalStoragePaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _file = Path.Combine(paths.RootDirectory, "whats-new-seen.txt");
    }

    /// <inheritdoc />
    public async Task<string?> GetLastSeenVersionAsync(CancellationToken cancellationToken = default) =>
        File.Exists(_file) ? (await File.ReadAllTextAsync(_file, cancellationToken)).Trim() : null;

    /// <inheritdoc />
    public async Task SetLastSeenVersionAsync(string version, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        await File.WriteAllTextAsync(_file, version.Trim(), cancellationToken);
    }
}
