namespace CommanderDeckBuilder.Core;

/// \brief Copies the deck library (decks, history, folders, tags) to a file and back; the card catalog is not in it.
public interface ILibraryBackup
{
    /// \brief Writes the whole library to a file, replacing it.
    /// \param file The file to write.
    /// \param cancellationToken Cancels the work.
    Task ExportAsync(string file, CancellationToken cancellationToken = default);

    /// \brief Replaces the whole library with a backup; the library there was is first copied aside.
    /// \param file The backup.
    /// \param cancellationToken Cancels the work.
    /// \return How many decks were restored, and the copy of the library there was.
    /// \exception InvalidDataException The file is not a backup, is damaged or comes from a newer version of the app.
    Task<LibraryRestored> RestoreAsync(string file, CancellationToken cancellationToken = default);

    /// \brief Gets the folder of the automatic backups, or null when they are off.
    Task<string?> GetAutomaticFolderAsync(CancellationToken cancellationToken = default);

    /// \brief Sets the folder of the automatic backups, or turns them off (null).
    Task SetAutomaticFolderAsync(string? folder, CancellationToken cancellationToken = default);

    /// \brief Writes today's automatic backup, unless it is off, already there or there is no deck; only the newest ones are kept.
    /// \return The file written, or null.
    Task<string?> RunAutomaticAsync(CancellationToken cancellationToken = default);
}

/// \brief The outcome of a restore.
/// \param Decks How many decks the library has now.
/// \param PreviousLibrary The copy of the library there was before.
public sealed record LibraryRestored(int Decks, string PreviousLibrary);
