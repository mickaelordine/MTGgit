using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;

namespace CommanderDeckBuilder.Tests;

public sealed class SqliteDeckRepositoryTests
{
    private const string SolRingId = "00000000-0000-0000-0000-00000000000a";
    private const string LightningBoltId = "00000000-0000-0000-0000-00000000000b";
    private const string SolRingPrinting = "10000000-0000-0000-0000-00000000000a";
    private const string LightningBoltPrinting = "10000000-0000-0000-0000-00000000000b";

    private static readonly DeckCommander Tymna = new("Tymna the Weaver", ColorIdentity.Parse("W,B"));
    private static readonly DeckCommander Kraum = new("Kraum, Ludevic's Opus", ColorIdentity.Parse("U,R"), DeckCommanderMechanic.Partner);

    [Fact]
    public async Task TheSamePrintingInTwoZonesIsSavedAsTwoEntries()
    {
        using var fixture = CatalogFixture();
        var repository = new SqliteDeckRepository(fixture.Paths);
        var id = Guid.NewGuid();
        var deck = Deck.Create(Tymna, Kraum);
        deck.AddCard(SolRingId, SolRingPrinting, DeckZone.Mainboard);
        deck.AddCard(SolRingId, SolRingPrinting, DeckZone.Sideboard);

        await repository.SaveAsync(id, "Two zones", deck);

        var zones = (await repository.LoadAsync(id))!.Deck.Entries.Select(entry => entry.Zone).Order();
        Assert.Equal([DeckZone.Mainboard, DeckZone.Sideboard], zones);
    }

    [Fact]
    public async Task ASavedDeckLoadsBackWithItsCommandersCardsZonesQuantitiesAndTags()
    {
        using var fixture = CatalogFixture();
        var repository = new SqliteDeckRepository(fixture.Paths);
        var id = Guid.NewGuid();
        var deck = Deck.Create(Tymna, Kraum);
        deck.AddCard(SolRingId, SolRingPrinting, DeckZone.Mainboard, ["#ramp", "#!staple"]);
        deck.IncrementCard(SolRingPrinting);
        deck.AddCard(LightningBoltId, LightningBoltPrinting, DeckZone.Sideboard);

        await repository.SaveAsync(id, "Tymna + Kraum", deck);
        var loaded = await repository.LoadAsync(id);

        Assert.NotNull(loaded);
        Assert.Equal("Tymna + Kraum", loaded.Name);
        Assert.Equal(Tymna, loaded.Deck.PrimaryCommander);
        Assert.Equal(Kraum, loaded.Deck.SecondaryCommander);
        var solRing = loaded.Deck.Entries.Single(entry => entry.OracleId == SolRingId);
        Assert.Equal((SolRingPrinting, 2, DeckZone.Mainboard), (solRing.SelectedPrintingScryfallId, solRing.Quantity, solRing.Zone));
        Assert.Equal(["#!staple", "#ramp"], solRing.Tags.Order(StringComparer.Ordinal));
        var bolt = loaded.Deck.Entries.Single(entry => entry.OracleId == LightningBoltId);
        Assert.Equal((LightningBoltPrinting, 1, DeckZone.Sideboard), (bolt.SelectedPrintingScryfallId, bolt.Quantity, bolt.Zone));
    }

    [Fact]
    public async Task CardDataComesFromTheCatalogSoALoadedDeckIsValidatedAgain()
    {
        using var fixture = CatalogFixture();
        var repository = new SqliteDeckRepository(fixture.Paths);
        var id = Guid.NewGuid();
        var deck = Deck.Create(new DeckCommander("Tymna the Weaver", ColorIdentity.Parse("W,B")));
        deck.AddCard(LightningBoltId, LightningBoltPrinting, DeckZone.Mainboard);

        await repository.SaveAsync(id, "Tymna", deck);
        var bolt = (await repository.LoadAsync(id))!.Deck.Entries.Single();

        Assert.Equal("Lightning Bolt", bolt.CardName);
        Assert.Equal("Instant", bolt.CardTypeLine);
        Assert.Equal(1m, bolt.ManaValue);
        Assert.True(bolt.HasColorIdentityViolation);
    }

    [Fact]
    public async Task PendingChangesSurviveARestartAndACleanDeckStaysClean()
    {
        using var fixture = CatalogFixture();
        var repository = new SqliteDeckRepository(fixture.Paths);
        var dirty = Deck.Create(Tymna);
        dirty.AddCard(SolRingId, SolRingPrinting, DeckZone.Mainboard);
        var clean = Deck.Create(Tymna);
        clean.AddCard(SolRingId, SolRingPrinting, DeckZone.Mainboard);
        clean.MarkAsClean();
        var dirtyId = Guid.NewGuid();
        var cleanId = Guid.NewGuid();

        await repository.SaveAsync(dirtyId, "Dirty", dirty);
        await repository.SaveAsync(cleanId, "Clean", clean);

        Assert.True((await repository.LoadAsync(dirtyId))!.Deck.IsDirty);
        Assert.False((await repository.LoadAsync(cleanId))!.Deck.IsDirty);
    }

    [Fact]
    public async Task PendingChangesSurviveEvenOnADeckWithoutCards()
    {
        using var fixture = CatalogFixture();
        var repository = new SqliteDeckRepository(fixture.Paths);
        var id = Guid.NewGuid();
        var deck = Deck.Create(Tymna);
        deck.ChangeSecondaryCommander(Kraum);

        await repository.SaveAsync(id, "Empty", deck);

        Assert.True((await repository.LoadAsync(id))!.Deck.IsDirty);
    }

    [Fact]
    public async Task SavingAgainReplacesTheDeck()
    {
        using var fixture = CatalogFixture();
        var repository = new SqliteDeckRepository(fixture.Paths);
        var id = Guid.NewGuid();
        var deck = Deck.Create(Tymna);
        deck.AddCard(SolRingId, SolRingPrinting, DeckZone.Mainboard);
        deck.AddCard(LightningBoltId, LightningBoltPrinting, DeckZone.Mainboard);
        await repository.SaveAsync(id, "First name", deck);

        deck.RemoveCard(SolRingPrinting);
        await repository.SaveAsync(id, "Second name", deck);
        var loaded = (await repository.LoadAsync(id))!;

        Assert.Equal("Second name", loaded.Name);
        Assert.Equal([LightningBoltId], loaded.Deck.Entries.Select(entry => entry.OracleId));
        Assert.Single(await repository.ListAsync());
    }

    [Fact]
    public async Task TheLibraryListsEveryDeckWithItsCommandersAndIdentity()
    {
        using var fixture = CatalogFixture();
        var repository = new SqliteDeckRepository(fixture.Paths);
        var pairId = Guid.NewGuid();
        var soloId = Guid.NewGuid();
        await repository.SaveAsync(pairId, "Pair", Deck.Create(Tymna, Kraum));
        await repository.SaveAsync(soloId, "Solo", Deck.Create(Tymna));

        var summaries = await repository.ListAsync();

        var pair = summaries.Single(summary => summary.Id == pairId);
        Assert.Equal("Pair", pair.Name);
        Assert.Equal(["Tymna the Weaver", "Kraum, Ludevic's Opus"], pair.CommanderNames);
        Assert.Equal(ColorIdentity.Parse("W,U,B,R"), pair.Identity);
        Assert.Equal(["Tymna the Weaver"], summaries.Single(summary => summary.Id == soloId).CommanderNames);
    }

    [Fact]
    public async Task AnUnknownDeckLoadsAsNothing()
    {
        using var fixture = CatalogFixture();

        Assert.Null(await new SqliteDeckRepository(fixture.Paths).LoadAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task TheFavoriteRankingIsStoredAndSurvivesDeckSaves()
    {
        using var fixture = CatalogFixture();
        var repository = new SqliteDeckRepository(fixture.Paths);
        Guid first = Guid.NewGuid(), second = Guid.NewGuid(), other = Guid.NewGuid();
        foreach (var id in new[] { first, second, other })
        {
            await repository.SaveAsync(id, id.ToString(), Deck.Create(Tymna));
        }

        await repository.SaveFavoritesAsync(new FavoriteRanking([second, first]));
        await repository.SaveAsync(first, "Renamed", Deck.Create(Tymna));

        var ranks = (await repository.ListAsync()).ToDictionary(summary => summary.Id, summary => summary.FavoriteRank);
        Assert.Equal((2, 1, (int?)null), (ranks[first], ranks[second], ranks[other]));
    }

    [Fact]
    public async Task SavingAShorterRankingClearsTheOldStars()
    {
        using var fixture = CatalogFixture();
        var repository = new SqliteDeckRepository(fixture.Paths);
        Guid first = Guid.NewGuid(), second = Guid.NewGuid();
        await repository.SaveAsync(first, "A", Deck.Create(Tymna));
        await repository.SaveAsync(second, "B", Deck.Create(Tymna));
        await repository.SaveFavoritesAsync(new FavoriteRanking([first, second]));

        await repository.SaveFavoritesAsync(new FavoriteRanking([second]));

        var ranks = (await repository.ListAsync()).ToDictionary(summary => summary.Id, summary => summary.FavoriteRank);
        Assert.Equal(((int?)null, 1), (ranks[first], ranks[second]));
    }

    [Fact]
    public async Task FoldersAreCreatedRenamedAndListed()
    {
        using var fixture = CatalogFixture();
        var repository = new SqliteDeckRepository(fixture.Paths);
        var cedh = new DeckFolder(Guid.NewGuid(), "cEDH", null);
        var turbo = new DeckFolder(Guid.NewGuid(), "Turbo", cedh.Id);

        await repository.SaveFolderAsync(cedh);
        await repository.SaveFolderAsync(turbo);
        await repository.SaveFolderAsync(turbo with { Name = "Turbo Combo" });

        Assert.Equal(
            [cedh, turbo with { Name = "Turbo Combo" }],
            (await repository.ListFoldersAsync()).OrderBy(folder => folder.ParentId is not null));
    }

    [Fact]
    public async Task ADeckMovedIntoAFolderStaysThereWhenSavedAgain()
    {
        using var fixture = CatalogFixture();
        var repository = new SqliteDeckRepository(fixture.Paths);
        var cedh = new DeckFolder(Guid.NewGuid(), "cEDH", null);
        await repository.SaveFolderAsync(cedh);
        var id = Guid.NewGuid();
        await repository.SaveAsync(id, "Tymna", Deck.Create(Tymna));

        await repository.MoveDeckAsync(id, cedh.Id);
        await repository.SaveAsync(id, "Tymna", Deck.Create(Tymna));

        Assert.Equal(cedh.Id, Assert.Single(await repository.ListAsync()).FolderId);
    }

    [Fact]
    public async Task DeletingAFolderMovesItsDecksAndSubFoldersToItsParent()
    {
        using var fixture = CatalogFixture();
        var repository = new SqliteDeckRepository(fixture.Paths);
        var casual = new DeckFolder(Guid.NewGuid(), "Casual", null);
        var cedh = new DeckFolder(Guid.NewGuid(), "cEDH", casual.Id);
        var turbo = new DeckFolder(Guid.NewGuid(), "Turbo", cedh.Id);
        foreach (var folder in new[] { casual, cedh, turbo })
        {
            await repository.SaveFolderAsync(folder);
        }

        var id = Guid.NewGuid();
        await repository.SaveAsync(id, "Tymna", Deck.Create(Tymna));
        await repository.MoveDeckAsync(id, cedh.Id);

        await repository.DeleteFolderAsync(cedh.Id);

        Assert.Equal([casual, turbo with { ParentId = casual.Id }], (await repository.ListFoldersAsync()).OrderBy(folder => folder.Name));
        Assert.Equal(casual.Id, Assert.Single(await repository.ListAsync()).FolderId);
    }

    private static SearchStorageFixture CatalogFixture()
    {
        var fixture = new SearchStorageFixture();
        fixture.Initialize();
        fixture.InsertCard(SolRingId, "Sol Ring", "sol ring", "", false, "Artifact");
        fixture.InsertCard(LightningBoltId, "Lightning Bolt", "lightning bolt", "R", false, "Instant", manaValue: 1);
        return fixture;
    }
}
