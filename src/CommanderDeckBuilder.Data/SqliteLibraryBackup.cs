using System.Globalization;
using CommanderDeckBuilder.Core;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Data;

/// \brief Library backups: a SQLite file with the schema of the local database and the library tables only.
/// \details A backup made by an older version is brought to the current schema, in a temporary copy, before it is restored.
public sealed class SqliteLibraryBackup : ILibraryBackup
{
    /// \brief The extension of the backup files.
    public const string Extension = ".mtggit";

    /// \brief How many automatic backups are kept.
    public const int AutomaticBackupsKept = 10;

    private const string AutomaticPrefix = "MTGgit-backup-";
    private const string DateFormat = "yyyy-MM-dd";

    /// \brief The tables of the library, referenced tables first. Every table that is not rebuilt from Scryfall belongs here.
    internal static readonly IReadOnlyList<string> LibraryTables =
    [
        "Folders", "Decks", "DeckCards", "DeckNotes", "DeckCommits", "DeckMerges", "DeckBranches", "DeckCurrentBranches",
        "DeckBranchDrafts", "TagColors", "TagUsages", "HiddenTags",
    ];

    private readonly LocalStoragePaths _paths;
    private readonly TimeProvider _time;
    private readonly string _settingFile;

    /// \brief Creates the service.
    /// \param paths The local storage paths.
    /// \param time Gives the date of the backups.
    public SqliteLibraryBackup(LocalStoragePaths paths, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(time);
        _paths = paths;
        _time = time;
        _settingFile = Path.Combine(paths.RootDirectory, "backup-folder.txt");
    }

    /// <inheritdoc />
    public Task ExportAsync(string file, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        return Task.Run(() => Export(file), cancellationToken);
    }

    /// <inheritdoc />
    public Task<LibraryRestored> RestoreAsync(string file, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);
        return Task.Run(() => Restore(file), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<string?> GetAutomaticFolderAsync(CancellationToken cancellationToken = default) =>
        File.Exists(_settingFile) && (await File.ReadAllTextAsync(_settingFile, cancellationToken)).Trim() is { Length: > 0 } folder ? folder : null;

    /// <inheritdoc />
    public async Task SetAutomaticFolderAsync(string? folder, CancellationToken cancellationToken = default)
    {
        if (folder is null)
        {
            File.Delete(_settingFile);
            return;
        }

        Directory.CreateDirectory(_paths.RootDirectory);
        await File.WriteAllTextAsync(_settingFile, folder, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<string?> RunAutomaticAsync(CancellationToken cancellationToken = default)
    {
        if (await GetAutomaticFolderAsync(cancellationToken) is not { } folder)
        {
            return null;
        }

        return await Task.Run(() =>
        {
            var file = Path.Combine(folder, $"{AutomaticPrefix}{Today.ToString(DateFormat, CultureInfo.InvariantCulture)}{Extension}");
            if (File.Exists(file) || CountDecks(_paths) == 0)
            {
                return null;
            }

            Directory.CreateDirectory(folder);
            Export(file);
            foreach (var old in Directory.GetFiles(folder, $"{AutomaticPrefix}*{Extension}").Where(IsAutomatic).OrderDescending(StringComparer.Ordinal).Skip(AutomaticBackupsKept))
            {
                File.Delete(old);
            }

            return file;
        }, cancellationToken);
    }

    private DateTimeOffset Today => _time.GetLocalNow();

    /// \brief Whether a file is named exactly like an automatic backup (any other file in the folder is the user's).
    private static bool IsAutomatic(string file) =>
        DateOnly.TryParseExact(Path.GetFileNameWithoutExtension(file)[AutomaticPrefix.Length..], DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    private void Export(string file) => InTemporaryStorage(copy =>
    {
        new SqliteDatabaseInitializer(copy).Initialize();
        CopyLibrary(from: _paths, to: copy);

        // Through a temporary name: a copy that fails halfway never replaces a good backup.
        var partial = file + ".tmp";
        File.Copy(copy.DatabaseFile, partial, overwrite: true);
        File.Move(partial, file, overwrite: true);
        return true;
    });

    private LibraryRestored Restore(string file) => InTemporaryStorage(copy =>
    {
        Directory.CreateDirectory(copy.DatabaseDirectory);
        File.Copy(file, copy.DatabaseFile);
        File.SetAttributes(copy.DatabaseFile, FileAttributes.Normal); // the backup may be read-only
        Check(copy);

        var aside = Path.Combine(_paths.RootDirectory, "Backups");
        Directory.CreateDirectory(aside);
        var previous = Path.Combine(aside, $"before-restore-{Today.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture)}{Extension}");
        Export(previous);

        CopyLibrary(from: copy, to: _paths);
        return new LibraryRestored(CountDecks(_paths), previous);
    });

    /// \brief Makes sure the file is a sound library, then brings it to the current schema.
    private static void Check(LocalStoragePaths copy)
    {
        try
        {
            using (var connection = Open(copy))
            {
                var tables = connection.Query<string>("SELECT name FROM sqlite_master WHERE type = 'table'").ToHashSet(StringComparer.Ordinal);
                if (!tables.IsSupersetOf(["Decks", "DeckCards", "DeckCommits"]) || connection.ExecuteScalar<long>("PRAGMA user_version") == 0)
                {
                    throw new InvalidDataException("This file is not an MTGgit backup.");
                }

                if (connection.ExecuteScalar<string>("PRAGMA quick_check(1)") != "ok")
                {
                    throw new InvalidDataException("This backup is damaged.");
                }
            }

            new SqliteDatabaseInitializer(copy).Initialize();
        }
        catch (NewerDatabaseSchemaException exception)
        {
            throw new InvalidDataException("This backup was made by a newer version of MTGgit. Update the app to restore it.", exception);
        }
        catch (SqliteException exception)
        {
            throw new InvalidDataException("This file is not an MTGgit backup, or it is damaged.", exception);
        }
    }

    /// \brief Replaces the library tables of a database with those of another one, all or nothing.
    private static void CopyLibrary(LocalStoragePaths from, LocalStoragePaths to)
    {
        using var connection = Open(to);
        connection.Execute("ATTACH DATABASE @File AS Source", new { File = from.DatabaseFile });
        using var transaction = connection.BeginTransaction(deferred: true); // an immediate one would also lock the source
        foreach (var table in LibraryTables.Reverse())
        {
            connection.Execute($"DELETE FROM main.{table}", transaction: transaction);
        }

        foreach (var table in LibraryTables)
        {
            var columns = string.Join(", ", connection.Query<string>(
                "SELECT name FROM pragma_table_info(@Table, 'main') INTERSECT SELECT name FROM pragma_table_info(@Table, 'Source')",
                new { Table = table },
                transaction));
            connection.Execute($"INSERT INTO main.{table} ({columns}) SELECT {columns} FROM Source.{table}", transaction: transaction);
        }

        transaction.Commit();
    }

    private static int CountDecks(LocalStoragePaths paths)
    {
        using var connection = Open(paths);
        return connection.ExecuteScalar<int>("SELECT COUNT(*) FROM Decks");
    }

    /// \brief Opens a connection of its own (not pooled: the attached database and the file are let go when it closes).
    private static SqliteConnection Open(LocalStoragePaths paths)
    {
        var connection = new SqliteConnection(paths.ConnectionString + ";Pooling=False");
        connection.Open();
        return connection;
    }

    /// \brief Runs some work with a temporary storage folder, deleted at the end.
    private static T InTemporaryStorage<T>(Func<LocalStoragePaths, T> work)
    {
        var copy = new LocalStoragePaths(Path.Combine(Path.GetTempPath(), "MTGgit", Guid.NewGuid().ToString("N")));
        try
        {
            return work(copy);
        }
        finally
        {
            using (var pooled = new SqliteConnection(copy.ConnectionString))
            {
                SqliteConnection.ClearPool(pooled);
            }

            try
            {
                if (Directory.Exists(copy.RootDirectory))
                {
                    Directory.Delete(copy.RootDirectory, recursive: true);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Still held (e.g. by the antivirus): the system cleans its temporary folder up.
            }
        }
    }
}
