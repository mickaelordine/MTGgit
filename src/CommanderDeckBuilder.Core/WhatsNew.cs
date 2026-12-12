namespace CommanderDeckBuilder.Core;

/// \brief The changes of one release, as the "What's new" banner lists them.
/// \param Version The release version ("0.1.3").
/// \param Changes The changes, one line each.
public sealed record ReleaseNote(string Version, IReadOnlyList<string> Changes);

/// \brief Gives the release notes shipped with the app, newest first.
public interface IReleaseNotesSource
{
    /// \brief Loads the release notes.
    /// \param cancellationToken Cancels the read.
    /// \return The notes, newest first.
    Task<IReadOnlyList<ReleaseNote>> LoadAsync(CancellationToken cancellationToken = default);
}

/// \brief Remembers the last version whose notes the user has seen.
public interface IWhatsNewStore
{
    /// \brief Gets the last version whose notes were seen.
    /// \param cancellationToken Cancels the read.
    /// \return The version, or null when none was recorded yet.
    Task<string?> GetLastSeenVersionAsync(CancellationToken cancellationToken = default);

    /// \brief Records the version whose notes were seen.
    /// \param version The version.
    /// \param cancellationToken Cancels the write.
    Task SetLastSeenVersionAsync(string version, CancellationToken cancellationToken = default);
}

/// \brief Decides which release notes the "What's new" banner shows.
public static class WhatsNew
{
    /// \brief Gets the notes to show after the app starts.
    /// \details Every release newer than the last seen one, up to the running one; when no last seen version is known
    ///          (first run with the banner), the newest notes up to the running version. Versions compare as numbers
    ///          ("0.1.10" > "0.1.9"); a pre-release suffix ("-beta") is ignored and unreadable versions are skipped.
    /// \param notes The shipped notes.
    /// \param lastSeenVersion The last version whose notes were seen, or null.
    /// \param currentVersion The running version.
    /// \return The notes to show, newest first (empty: no banner).
    public static IReadOnlyList<ReleaseNote> ToShow(IEnumerable<ReleaseNote> notes, string? lastSeenVersion, string currentVersion)
    {
        ArgumentNullException.ThrowIfNull(notes);
        if (ParseVersion(currentVersion) is not { } current)
        {
            return [];
        }

        var released = notes
            .Select(note => (Note: note, Version: ParseVersion(note.Version)))
            .Where(note => note.Version is not null && note.Version <= current)
            .OrderByDescending(note => note.Version)
            .ToArray();
        return ParseVersion(lastSeenVersion) is { } lastSeen
            ? released.Where(note => note.Version > lastSeen).Select(note => note.Note).ToArray()
            : released.Take(1).Select(note => note.Note).ToArray();
    }

    private static Version? ParseVersion(string? text)
    {
        var core = text?.Split('-', '+')[0].Trim();
        if (!Version.TryParse(core, out var version))
        {
            return null;
        }

        // "1.2" and "1.2.0" are the same release.
        return new Version(version.Major, version.Minor, Math.Max(version.Build, 0));
    }
}
