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

    private readonly LocalStoragePaths _paths;

    /// \brief Initializes the database initializer.
    /// \param paths The local storage paths used for database creation.
    public SqliteDatabaseInitializer(LocalStoragePaths paths)
    {
        _paths = paths;
    }

    /// \brief Creates required directories and all missing SQLite tables.
    /// \return This method completes after schema initialization.
    public void Initialize()
    {
        Directory.CreateDirectory(_paths.DatabaseDirectory);
        Directory.CreateDirectory(_paths.ImageCacheDirectory);

        using var connection = new SqliteConnection(_paths.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = Schema;
        command.ExecuteNonQuery();
    }
}
