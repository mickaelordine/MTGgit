using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;

namespace CommanderDeckBuilder.Tests;

/// \brief The win/loss record is stored with the deck, outside its cards (round 6, R4).
public sealed class SqliteDeckRecordTests
{
    private static readonly DeckCommander Krenko = new("Krenko, Mob Boss", ColorIdentity.Parse("R"));

    [Fact]
    public async Task TheRecordIsSavedAndLoadedWithTheDeck()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var repository = new SqliteDeckRepository(fixture.Paths);
        var id = Guid.NewGuid();
        await repository.SaveAsync(id, "Goblins", Deck.Create(Krenko));

        await repository.SaveRecordAsync(id, new GameRecord(3, 1));

        Assert.Equal(new GameRecord(3, 1), (await repository.LoadAsync(id))!.Record);
    }

    [Fact]
    public async Task SavingTheDeckAgainKeepsTheRecord()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var repository = new SqliteDeckRepository(fixture.Paths);
        var id = Guid.NewGuid();
        var deck = Deck.Create(Krenko);
        await repository.SaveAsync(id, "Goblins", deck);
        await repository.SaveRecordAsync(id, new GameRecord(2, 5));

        await repository.SaveAsync(id, "Goblins!", deck);

        Assert.Equal(new GameRecord(2, 5), (await repository.LoadAsync(id))!.Record);
    }

    [Fact]
    public async Task ANewDeckLoadsWithNoGames()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var repository = new SqliteDeckRepository(fixture.Paths);
        var id = Guid.NewGuid();
        await repository.SaveAsync(id, "Goblins", Deck.Create(Krenko));

        Assert.Equal(GameRecord.None, (await repository.LoadAsync(id))!.Record);
    }
}

/// \brief Every tag used in the library, for the global tags offered in every deck (round 7, R4).
public sealed class SqliteDeckTagsTests
{
    private static readonly DeckCommander Krenko = new("Krenko, Mob Boss", ColorIdentity.Parse("R"));

    [Fact]
    public async Task TheTagsOfEveryDeckAreListedOnce()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var repository = new SqliteDeckRepository(fixture.Paths);
        var first = Deck.Create(Krenko);
        first.AddCard("o-ring", "p-ring", DeckZone.Mainboard, ["#!ramp", "#goblins"]);
        var second = Deck.Create(Krenko);
        second.AddCard("o-ring", "p-ring", DeckZone.Mainboard, ["#!ramp", "#!mill"]);
        await repository.SaveAsync(Guid.NewGuid(), "One", first);
        await repository.SaveAsync(Guid.NewGuid(), "Two", second);

        var tags = await repository.ListTagsAsync();

        Assert.Equal(["#!mill", "#!ramp", "#goblins"], tags.Order(StringComparer.Ordinal));
    }
}
