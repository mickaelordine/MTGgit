using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;

namespace CommanderDeckBuilder.Tests;

/// \brief The personal notes are stored with the deck, outside its cards (deck notes, slice 1).
public sealed class SqliteDeckNotesTests
{
    private static readonly DeckCommander Krenko = new("Krenko, Mob Boss", ColorIdentity.Parse("R"));

    [Fact]
    public async Task TheNotesAreSavedAndLoadedWithTheDeckLineBreaksIncluded()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var repository = new SqliteDeckRepository(fixture.Paths);
        var id = Guid.NewGuid();
        await repository.SaveAsync(id, "Goblins", Deck.Create(Krenko));

        await repository.SaveNotesAsync(id, "Mulligan hands without a 2-drop.\nTry Goblin Bombardment.");

        Assert.Equal("Mulligan hands without a 2-drop.\nTry Goblin Bombardment.", (await repository.LoadAsync(id))!.Notes);
    }

    [Fact]
    public async Task SavingTheDeckAgainKeepsTheNotes()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var repository = new SqliteDeckRepository(fixture.Paths);
        var id = Guid.NewGuid();
        var deck = Deck.Create(Krenko);
        await repository.SaveAsync(id, "Goblins", deck);
        await repository.SaveNotesAsync(id, "Too few lands");

        await repository.SaveAsync(id, "Goblins!", deck);

        Assert.Equal("Too few lands", (await repository.LoadAsync(id))!.Notes);
    }

    [Fact]
    public async Task DeletingTheDeckDeletesItsNotes()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var repository = new SqliteDeckRepository(fixture.Paths);
        var id = Guid.NewGuid();
        await repository.SaveAsync(id, "Goblins", Deck.Create(Krenko));
        await repository.SaveNotesAsync(id, "Too few lands");

        await repository.DeleteDeckAsync(id);
        await repository.SaveAsync(id, "Goblins again", Deck.Create(Krenko));

        Assert.Equal(string.Empty, (await repository.LoadAsync(id))!.Notes);
    }

    [Fact]
    public async Task ANewDeckLoadsWithoutNotes()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var repository = new SqliteDeckRepository(fixture.Paths);
        var id = Guid.NewGuid();
        await repository.SaveAsync(id, "Goblins", Deck.Create(Krenko));

        Assert.Equal(string.Empty, (await repository.LoadAsync(id))!.Notes);
    }
}
