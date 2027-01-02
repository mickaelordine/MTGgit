using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Tests;

/// \brief The deck notes left the app (round 20), but the notes written with an older version still go with their deck.
public sealed class SqliteDeckNotesTests
{
    [Fact]
    public async Task DeletingADeckDeletesTheNotesOfAnOlderVersion()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var repository = new SqliteDeckRepository(fixture.Paths);
        var id = Guid.NewGuid();
        await repository.SaveAsync(id, "Goblins", Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R"))));
        await using var connection = new SqliteConnection(fixture.Paths.ConnectionString);
        await connection.ExecuteAsync("INSERT INTO DeckNotes (DeckId, Notes) VALUES (@Id, 'Too few lands')", new { Id = id.ToString("D") });

        await repository.DeleteDeckAsync(id);

        Assert.Equal(0, await connection.ExecuteScalarAsync<long>("SELECT COUNT(*) FROM DeckNotes"));
    }
}
