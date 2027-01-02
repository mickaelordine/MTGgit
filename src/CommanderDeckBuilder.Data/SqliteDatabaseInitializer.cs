using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Data;

/// \brief Creates the local SQLite database directories and schema.
public sealed class SqliteDatabaseInitializer
{
    private const string Schema = """
        CREATE TABLE IF NOT EXISTS Cards (
            Id TEXT NOT NULL PRIMARY KEY,
            Name TEXT NOT NULL,
            ColorIdentity TEXT NOT NULL,
            SetCode TEXT,
            CollectorNumber TEXT,
            ImageUri TEXT
        );

        CREATE TABLE IF NOT EXISTS Decks (
            Id TEXT NOT NULL PRIMARY KEY,
            Name TEXT NOT NULL,
            PrimaryCommanderName TEXT NOT NULL,
            PrimaryCommanderIdentity TEXT NOT NULL,
            SecondaryCommanderName TEXT,
            SecondaryCommanderIdentity TEXT,
            SecondaryCommanderMechanic TEXT,
            HasPendingChanges INTEGER NOT NULL,
            FavoriteRank INTEGER,
            FolderId TEXT,
            Wins INTEGER NOT NULL DEFAULT 0,
            Losses INTEGER NOT NULL DEFAULT 0,
            CreatedAt TEXT NOT NULL,
            UpdatedAt TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS DeckCards (
            DeckId TEXT NOT NULL,
            Position INTEGER NOT NULL,
            OracleId TEXT NOT NULL,
            PrintingId TEXT NOT NULL,
            Zone TEXT NOT NULL,
            Quantity INTEGER NOT NULL,
            Tags TEXT NOT NULL,
            PRIMARY KEY (DeckId, PrintingId, Zone),
            FOREIGN KEY (DeckId) REFERENCES Decks (Id)
        );

        CREATE TABLE IF NOT EXISTS Folders (
            Id TEXT NOT NULL PRIMARY KEY,
            Name TEXT NOT NULL,
            ParentId TEXT
        );

        CREATE TABLE IF NOT EXISTS TagColors (
            Tag TEXT NOT NULL PRIMARY KEY,
            Color TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS TagUsages (
            Tag TEXT NOT NULL,
            DeckId TEXT NOT NULL,
            UsedAt TEXT NOT NULL,
            PRIMARY KEY (Tag, DeckId)
        );

        CREATE TABLE IF NOT EXISTS DeckCommits (
            CommitId TEXT NOT NULL PRIMARY KEY,
            DeckId TEXT NOT NULL,
            ParentCommitId TEXT,
            BranchName TEXT NOT NULL,
            CommitMessage TEXT NOT NULL CHECK (length(trim(CommitMessage)) > 0),
            TimestampUtc TEXT NOT NULL,
            SnapshotJson TEXT NOT NULL
        );

        CREATE INDEX IF NOT EXISTS IX_DeckCommits_DeckId ON DeckCommits (DeckId);

        CREATE TABLE IF NOT EXISTS DeckBranches (
            DeckId TEXT NOT NULL,
            BranchName TEXT NOT NULL DEFAULT 'main',
            HeadCommitId TEXT NOT NULL,
            PRIMARY KEY (DeckId, BranchName)
        );

        CREATE TABLE IF NOT EXISTS OracleCards (
            OracleId TEXT NOT NULL PRIMARY KEY,
            Name TEXT NOT NULL,
            NormalizedName TEXT NOT NULL,
            ManaCost TEXT,
            Cmc REAL NOT NULL,
            TypeLine TEXT NOT NULL,
            OracleText TEXT,
            ColorIdentity TEXT NOT NULL,
            CommanderLegality TEXT
        );

        CREATE TABLE IF NOT EXISTS CardPrintings (
            ScryfallId TEXT NOT NULL PRIMARY KEY,
            OracleId TEXT NOT NULL,
            SetCode TEXT NOT NULL,
            SetName TEXT NOT NULL,
            CollectorNumber TEXT NOT NULL,
            Rarity TEXT NOT NULL,
            ReleasedAt TEXT,
            ImageUriNormal TEXT,
            ImageUriArtCrop TEXT,
            BackImageUriNormal TEXT,
            PriceEur TEXT,
            PriceUsd TEXT,
            FOREIGN KEY (OracleId) REFERENCES OracleCards (OracleId)
        );

        -- Deck-list lookups (import, bulk add, printings of a card) reach the printings through these.
        CREATE INDEX IF NOT EXISTS IX_CardPrintings_OracleId ON CardPrintings (OracleId);
        CREATE INDEX IF NOT EXISTS IX_CardPrintings_SetCollector ON CardPrintings (SetCode COLLATE NOCASE, CollectorNumber);

        CREATE TABLE IF NOT EXISTS Commanders (
            OracleId TEXT NOT NULL PRIMARY KEY,
            FOREIGN KEY (OracleId) REFERENCES OracleCards (OracleId)
        );

        -- Token objects of the snapshot, kept apart from the deck cards (never searched, never in a deck).
        CREATE TABLE IF NOT EXISTS Tokens (
            ScryfallId TEXT NOT NULL PRIMARY KEY,
            Name TEXT NOT NULL,
            TypeLine TEXT NOT NULL,
            PowerToughness TEXT,
            ImageUriNormal TEXT
        );

        -- The tokens each card can make (Scryfall `all_parts`, component "token").
        CREATE TABLE IF NOT EXISTS CardTokens (
            OracleId TEXT NOT NULL,
            TokenScryfallId TEXT NOT NULL,
            TokenName TEXT NOT NULL,
            TokenTypeLine TEXT NOT NULL,
            PRIMARY KEY (OracleId, TokenScryfallId)
        );

        CREATE TABLE IF NOT EXISTS SyncMetadata (
            DatasetName TEXT NOT NULL PRIMARY KEY,
            UpdatedAt TEXT NOT NULL
        );
        """;

    /// \brief The schema version of the baseline above (every table of the first public release).
    private const int BaselineVersion = 1;

    /// \brief The changes made to the schema after the baseline, in order. From the first public release on, a schema
    /// change is never an edit of the baseline: it is a new migration at the end of this list (version + 1).
    private static readonly SchemaMigration[] Migrations =
    [
        // Round 11: tags taken out of the Add Tag suggestions ("Remove" on a suggested tag).
        new(2, "CREATE TABLE IF NOT EXISTS HiddenTags (Tag TEXT NOT NULL PRIMARY KEY);"),
        // Round 19: the mana each card can produce. Forgetting the sync date makes the next sync download the catalog
        // again, so the table gets filled.
        new(3, """
            CREATE TABLE IF NOT EXISTS CardProducedMana (OracleId TEXT NOT NULL PRIMARY KEY, Symbols TEXT NOT NULL);
            DELETE FROM SyncMetadata;
            """),
        // Personal notes of each deck (library data, outside the deck's history); a deck without a row has none.
        // No longer used since round 20; the table stays so that the notes already written are not destroyed.
        new(4, "CREATE TABLE IF NOT EXISTS DeckNotes (DeckId TEXT NOT NULL PRIMARY KEY, Notes TEXT NOT NULL);"),
        // Scryfall's community tags of every card (dataset "oracle-tags"), compared by Find similar.
        new(5, """
            CREATE TABLE IF NOT EXISTS OracleTags (TagNumber INTEGER NOT NULL PRIMARY KEY, TagId TEXT NOT NULL, Slug TEXT NOT NULL, ParentIds TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS CardOracleTags (OracleId TEXT NOT NULL, TagNumber INTEGER NOT NULL, PRIMARY KEY (OracleId, TagNumber)) WITHOUT ROWID;
            """),
        // Deck branches: the one each deck is on (no row: main), the working copy of the others, the commits merged by
        // the merge commits.
        new(6, """
            CREATE TABLE IF NOT EXISTS DeckCurrentBranches (DeckId TEXT NOT NULL PRIMARY KEY, BranchName TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS DeckBranchDrafts (DeckId TEXT NOT NULL, BranchName TEXT NOT NULL, SnapshotJson TEXT NOT NULL, PRIMARY KEY (DeckId, BranchName));
            CREATE TABLE IF NOT EXISTS DeckMerges (CommitId TEXT NOT NULL PRIMARY KEY, MergedCommitId TEXT NOT NULL);
            """),
    ];

    private readonly LocalStoragePaths _paths;
    private readonly IReadOnlyList<SchemaMigration> _migrations;

    /// \brief Initializes the database initializer.
    /// \param paths The local storage paths used for database creation.
    public SqliteDatabaseInitializer(LocalStoragePaths paths)
        : this(paths, Migrations)
    {
    }

    /// \brief Initializes the database initializer with its own migrations (tests).
    /// \param paths The local storage paths used for database creation.
    /// \param migrations The migrations after the baseline, versions 2, 3, … in order.
    internal SqliteDatabaseInitializer(LocalStoragePaths paths, IReadOnlyList<SchemaMigration> migrations)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(migrations);
        if (migrations.Select((migration, index) => migration.Version != BaselineVersion + 1 + index).Any(wrong => wrong))
        {
            throw new ArgumentException("Migrations must be numbered 2, 3, … in order.", nameof(migrations));
        }

        _paths = paths;
        _migrations = migrations;
    }

    /// \brief Gets the schema version this app writes.
    public static int LatestVersion => LatestOf(Migrations);

    /// \brief The version a database reaches with the baseline and these migrations.
    private static int LatestOf(IReadOnlyCollection<SchemaMigration> migrations) => BaselineVersion + migrations.Count;

    /// \brief Creates the required directories, then brings the database to the latest schema version: a new or
    /// pre-release database (version 0) gets the baseline, then every missing migration runs in order, each in its own
    /// transaction (a failing one leaves the database at the previous version).
    /// \exception NewerDatabaseSchemaException Thrown when the database was written by a newer version of the app.
    public void Initialize()
    {
        Directory.CreateDirectory(_paths.DatabaseDirectory);
        Directory.CreateDirectory(_paths.ImageCacheDirectory);

        using var connection = new SqliteConnection(_paths.ConnectionString);
        connection.Open();
        var version = ReadVersion(connection);
        var latest = LatestOf(_migrations);
        if (version > latest)
        {
            throw new NewerDatabaseSchemaException(version, latest);
        }

        if (version < BaselineVersion)
        {
            Apply(connection, new SchemaMigration(BaselineVersion, Schema));
        }
        else if (version < latest)
        {
            BackUp(connection, version);
        }

        foreach (var migration in _migrations.Where(migration => migration.Version > version))
        {
            Apply(connection, migration);
        }
    }

    /// \brief Copies the database next to itself ("commander-deck-builder.v4.bak") before it is migrated, in place of the
    /// backup of an older migration.
    /// \details Every migration is all or nothing, so a copy that cannot be made (e.g. a full disk) does not stop the app.
    private void BackUp(SqliteConnection connection, int version)
    {
        var name = Path.GetFileNameWithoutExtension(_paths.DatabaseFile);
        var backup = Path.Combine(_paths.DatabaseDirectory, $"{name}.v{version}.bak");
        var partial = backup + ".tmp";
        try
        {
            File.Delete(partial);
            using (var copy = new SqliteConnection($"Data Source={partial};Pooling=False"))
            {
                copy.Open();
                connection.BackupDatabase(copy);
            }

            File.Move(partial, backup, overwrite: true);
            foreach (var older in Enumerable.Range(BaselineVersion, version - BaselineVersion))
            {
                File.Delete(Path.Combine(_paths.DatabaseDirectory, $"{name}.v{older}.bak"));
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or SqliteException)
        {
            System.Diagnostics.Trace.TraceWarning($"The database could not be backed up before its migration: {exception.Message}");
        }
    }

    private static int ReadVersion(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        return Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    /// \brief Runs one migration and records its version, all or nothing.
    private static void Apply(SqliteConnection connection, SchemaMigration migration)
    {
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"{migration.Sql}\nPRAGMA user_version = {migration.Version};";
        command.ExecuteNonQuery();
        transaction.Commit();
    }
}

/// \brief The local database was written by a newer version of the app: it is left untouched, the app must be updated.
public sealed class NewerDatabaseSchemaException : InvalidOperationException
{
    /// \brief Creates the exception.
    /// \param databaseVersion The schema version of the database.
    /// \param appVersion The newest schema version this app knows.
    public NewerDatabaseSchemaException(int databaseVersion, int appVersion)
        : base($"The local database (schema version {databaseVersion}) was written by a newer version of MTGgit, which " +
               $"knows up to version {appVersion}. Update the app to open it.")
    {
    }
}

/// \brief One change of the local database schema.
/// \param Version The schema version it brings the database to.
/// \param Sql The statements of the change.
public sealed record SchemaMigration(int Version, string Sql);
