using System.IO;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;
using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Time.Testing;

namespace CommanderDeckBuilder.Tests;

/// \brief Library backups: export, restore, automatic copies.
public sealed class SqliteLibraryBackupTests : IDisposable
{
    private readonly SearchStorageFixture _fixture = new();
    private readonly SearchStorageFixture _other = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2027, 1, 2, 12, 0, 0, TimeSpan.Zero));
    private readonly SqliteLibraryBackup _backup;
    private readonly string _file;

    public SqliteLibraryBackupTests()
    {
        _fixture.Initialize();
        _other.Initialize();
        _backup = new SqliteLibraryBackup(_fixture.Paths, _time);
        _file = Path.Combine(_fixture.Paths.RootDirectory, "library.mtggit");
    }

    public void Dispose()
    {
        _fixture.Dispose();
        _other.Dispose();
    }

    [Fact]
    public async Task ABackupBringsTheLibraryToAnotherComputer()
    {
        var folder = new DeckFolder(Guid.NewGuid(), "cEDH", null);
        var inner = new DeckFolder(Guid.NewGuid(), "Turbo", folder.Id);
        var decks = new SqliteDeckRepository(_fixture.Paths);
        await decks.SaveFolderAsync(folder);
        await decks.SaveFolderAsync(inner);
        var id = await SaveDeckAsync(_fixture, "Goblins");
        await decks.MoveDeckAsync(id, inner.Id);
        var replaced = await SaveDeckAsync(_other, "Replaced");
        _other.InsertCard("ring", "Sol Ring", "sol ring", "", false);

        await _backup.ExportAsync(_file);
        var restored = await new SqliteLibraryBackup(_other.Paths, _time).RestoreAsync(_file);

        Assert.Equal(1, restored.Decks);
        var library = new SqliteDeckRepository(_other.Paths);
        var deck = Assert.Single(await library.ListAsync());
        Assert.Equal((id, "Goblins", (Guid?)inner.Id), (deck.Id, deck.Name, deck.FolderId));
        Assert.Equal("Sol Ring", Assert.Single((await library.LoadAsync(id))!.Deck.Entries).CardName);
        Assert.Equal("Initial deck creation", Assert.Single(await new SqliteDeckHistoryStore(_other.Paths).ListAsync(id)).Message);
        Assert.Null(await new SqliteDeckHistoryStore(_other.Paths).GetHeadAsync(replaced));
        Assert.Equal(1, Count(_other.Paths, "OracleCards")); // the catalog is left alone

        // The library there was can be brought back.
        await new SqliteLibraryBackup(_other.Paths, _time).RestoreAsync(restored.PreviousLibrary);
        Assert.Equal("Replaced", Assert.Single(await library.ListAsync()).Name);
    }

    [Fact]
    public async Task TheCatalogIsNotInTheBackup()
    {
        _fixture.InsertCard("ring", "Sol Ring", "sol ring", "", false);

        await _backup.ExportAsync(_file);

        using var connection = new SqliteConnection($"Data Source={_file};Pooling=False");
        Assert.Equal(0, connection.ExecuteScalar<int>("SELECT COUNT(*) FROM OracleCards"));
    }

    [Fact]
    public void EveryTableIsEitherInTheBackupOrRebuiltFromTheWeb()
    {
        string[] catalog =
        [
            "CardOracleTags", "CardPrintings", "CardProducedMana", "Cards", "CardTokens", "Commanders", "OracleCards", "OracleTags", "SyncMetadata", "Tokens",
        ];
        using var connection = new SqliteConnection(_fixture.Paths.ConnectionString);
        var tables = connection.Query<string>("SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%'");

        Assert.Empty(tables.Except(SqliteLibraryBackup.LibraryTables).Except(catalog));
    }

    [Theory]
    [InlineData("not a database")]
    [InlineData("")]
    public async Task AFileThatIsNotABackupIsRefusedAndTheLibraryStays(string content)
    {
        await SaveDeckAsync(_fixture, "Goblins");
        await File.WriteAllTextAsync(_file, content);

        await Assert.ThrowsAsync<InvalidDataException>(() => _backup.RestoreAsync(_file));

        Assert.Equal(1, Count(_fixture.Paths, "Decks"));
    }

    [Fact]
    public async Task ABackupOfANewerVersionIsRefused()
    {
        await SaveDeckAsync(_fixture, "Goblins");
        await _backup.ExportAsync(_file);
        Execute($"Data Source={_file};Pooling=False", "PRAGMA user_version = 99");

        var refused = await Assert.ThrowsAsync<InvalidDataException>(() => _backup.RestoreAsync(_file));

        Assert.Contains("newer version", refused.Message);
        Assert.Equal(1, Count(_fixture.Paths, "Decks"));
    }

    [Fact]
    public async Task ABackupOfAnOlderVersionIsBroughtUpToDate()
    {
        await SaveDeckAsync(_fixture, "Goblins");
        await _backup.ExportAsync(_file);
        Execute($"Data Source={_file};Pooling=False", "DROP TABLE DeckMerges; DROP TABLE DeckBranchDrafts; DROP TABLE DeckCurrentBranches; PRAGMA user_version = 5");

        Assert.Equal(1, (await _backup.RestoreAsync(_file)).Decks);
    }

    [Fact]
    public async Task AutomaticBackupsAreOffUntilAFolderIsChosen()
    {
        await SaveDeckAsync(_fixture, "Goblins");

        Assert.Null(await _backup.GetAutomaticFolderAsync());
        Assert.Null(await _backup.RunAutomaticAsync());

        await _backup.SetAutomaticFolderAsync(Folder);
        Assert.Equal(Folder, await _backup.GetAutomaticFolderAsync());
        await _backup.SetAutomaticFolderAsync(null);
        Assert.Null(await _backup.GetAutomaticFolderAsync());
    }

    [Fact]
    public async Task OneAutomaticBackupIsMadeADayAndTheNewestTenAreKept()
    {
        await SaveDeckAsync(_fixture, "Goblins");
        await _backup.SetAutomaticFolderAsync(Folder);
        Directory.CreateDirectory(Folder);
        var mine = Path.Combine(Folder, "MTGgit-backup-before-the-tournament.mtggit");
        await File.WriteAllTextAsync(mine, "mine");

        for (var day = 0; day < 12; day++)
        {
            Assert.NotNull(await _backup.RunAutomaticAsync());
            Assert.Null(await _backup.RunAutomaticAsync());
            _time.Advance(TimeSpan.FromDays(1));
        }

        var files = Directory.GetFiles(Folder).Where(file => file != mine).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(10, files.Length);
        Assert.Equal(("MTGgit-backup-2027-01-04.mtggit", "MTGgit-backup-2027-01-13.mtggit"), (files[0], files[^1]));
        Assert.True(File.Exists(mine));
    }

    [Fact]
    public async Task AnEmptyLibraryIsNotBackedUpAutomatically()
    {
        await _backup.SetAutomaticFolderAsync(Folder);

        Assert.Null(await _backup.RunAutomaticAsync());
    }

    private string Folder => Path.Combine(_fixture.Paths.RootDirectory, "OneDrive");

    private static async Task<Guid> SaveDeckAsync(SearchStorageFixture storage, string name)
    {
        var id = Guid.NewGuid();
        var deck = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));
        deck.AddCard("ring", "p-ring", DeckZone.Mainboard, ["#ramp"], new OracleCard("Sol Ring", "Artifact", ColorIdentity.Parse("")));
        await new SqliteDeckRepository(storage.Paths).SaveAsync(id, name, deck);
        await new DeckVersionControlService(new SqliteDeckHistoryStore(storage.Paths), new DeckDiffService(), TimeProvider.System).InitializeAsync(id, deck);
        return id;
    }

    private static int Count(LocalStoragePaths paths, string table)
    {
        using var connection = new SqliteConnection(paths.ConnectionString);
        return connection.ExecuteScalar<int>($"SELECT COUNT(*) FROM {table}");
    }

    private static void Execute(string connectionString, string sql)
    {
        using var connection = new SqliteConnection(connectionString);
        connection.Execute(sql);
    }
}
