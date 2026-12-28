using System.IO;
using CommanderDeckBuilder.Data;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Tests;

/// \brief The local database knows its schema version and applies the missing migrations in order (#25, slice 2).
public sealed class SchemaVersionTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "CommanderDeckBuilderTests", Guid.NewGuid().ToString("N"));
    private readonly LocalStoragePaths _paths;

    public SchemaVersionTests() => _paths = new LocalStoragePaths(_root);

    public void Dispose() => TempFolder.Delete(_root);

    // Suite: schema version
    [Fact]
    public void ANewDatabaseIsAtTheLatestVersion()
    {
        new SqliteDatabaseInitializer(_paths).Initialize();

        Assert.Equal(SqliteDatabaseInitializer.LatestVersion, Version());
    }

    [Fact]
    public void MigrationsRunInOrderFromTheStoredVersion()
    {
        new SqliteDatabaseInitializer(_paths, [new SchemaMigration(2, "CREATE TABLE Extra (Id INTEGER);")]).Initialize();

        new SqliteDatabaseInitializer(_paths,
        [
            new SchemaMigration(2, "CREATE TABLE Extra (Id INTEGER);"),
            new SchemaMigration(3, "ALTER TABLE Extra ADD COLUMN Note TEXT;"),
        ]).Initialize();

        Assert.Equal(3, Version());
        Assert.Contains("Note", Query<string>("SELECT name FROM pragma_table_info('Extra')"));
    }

    [Fact]
    public void AFailingMigrationLeavesThePreviousVersion()
    {
        var initializer = new SqliteDatabaseInitializer(_paths,
        [
            new SchemaMigration(2, "CREATE TABLE Extra (Id INTEGER);"),
            new SchemaMigration(3, "CREATE TABLE Broken (Id INTEGER); THIS IS NOT SQL;"),
        ]);

        Assert.ThrowsAny<SqliteException>(initializer.Initialize);

        Assert.Equal(2, Version());
        Assert.DoesNotContain("Broken", Query<string>("SELECT name FROM sqlite_master WHERE type = 'table'"));
    }

    [Fact]
    public void ADatabaseFromANewerAppIsRefused()
    {
        new SqliteDatabaseInitializer(_paths).Initialize();
        Execute("PRAGMA user_version = 99;");

        var error = Assert.Throws<NewerDatabaseSchemaException>(new SqliteDatabaseInitializer(_paths).Initialize);

        Assert.Contains("newer version", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(99, Version());
    }

    // verification
    [Fact]
    public void InitializingTwiceChangesNothing()
    {
        var initializer = new SqliteDatabaseInitializer(_paths, [new SchemaMigration(2, "CREATE TABLE Extra (Id INTEGER);")]);

        initializer.Initialize();
        initializer.Initialize();

        Assert.Equal(2, Version());
    }

    [Fact]
    public void APreReleaseDatabaseKeepsItsDecksAndIsMigratedToTheLatestVersion()
    {
        new SqliteDatabaseInitializer(_paths).Initialize();
        Execute("""
            INSERT INTO Decks (Id, Name, PrimaryCommanderName, PrimaryCommanderIdentity, HasPendingChanges, CreatedAt, UpdatedAt)
            VALUES ('deck-1', 'Goblins', 'Krenko', 'R', 0, '2026-01-01', '2026-01-01');
            PRAGMA user_version = 0;
            """);

        new SqliteDatabaseInitializer(_paths).Initialize();

        Assert.Equal(SqliteDatabaseInitializer.LatestVersion, Version());
        Assert.Equal(["Goblins"], Query<string>("SELECT Name FROM Decks"));
    }

    [Fact]
    public void AVersionOneDatabaseGainsTheHiddenTagsTable()
    {
        new SqliteDatabaseInitializer(_paths).Initialize();
        Execute("DROP TABLE HiddenTags; PRAGMA user_version = 1;");

        new SqliteDatabaseInitializer(_paths).Initialize();

        Assert.Equal(["HiddenTags"], Query<string>("SELECT name FROM sqlite_master WHERE type = 'table' AND name = 'HiddenTags'"));
    }

    [Fact]
    public void AVersionTwoDatabaseGainsTheProducedManaAndDownloadsTheCatalogAgain()
    {
        new SqliteDatabaseInitializer(_paths).Initialize();
        Execute("DROP TABLE CardProducedMana; INSERT INTO SyncMetadata VALUES ('default-cards', '2026-12-01'); PRAGMA user_version = 2;");

        new SqliteDatabaseInitializer(_paths).Initialize();

        Assert.Equal(["CardProducedMana"], Query<string>("SELECT name FROM sqlite_master WHERE type = 'table' AND name = 'CardProducedMana'"));
        Assert.Empty(Query<string>("SELECT UpdatedAt FROM SyncMetadata"));
    }

    [Fact]
    public void AVersionThreeDatabaseGainsTheDeckNotesTable()
    {
        new SqliteDatabaseInitializer(_paths).Initialize();
        Execute("DROP TABLE DeckNotes; PRAGMA user_version = 3;");

        new SqliteDatabaseInitializer(_paths).Initialize();

        Assert.Equal(4, Version());
        Assert.Equal(["DeckNotes"], Query<string>("SELECT name FROM sqlite_master WHERE type = 'table' AND name = 'DeckNotes'"));
    }

    private int Version() => int.Parse(Query<int>("PRAGMA user_version").Single());

    private string[] Query<T>(string sql) where T : notnull
    {
        using var connection = new SqliteConnection(_paths.ConnectionString);
        return connection.Query<T>(sql).Select(value => value.ToString()!).ToArray();
    }

    private void Execute(string sql)
    {
        using var connection = new SqliteConnection(_paths.ConnectionString);
        connection.Execute(sql);
    }
}
