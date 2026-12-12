using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;

namespace CommanderDeckBuilder.Tests;

/// \brief Deck-list import resolves cards against the local catalog (#7).
public sealed class SqliteDeckCardCatalogTests
{
    private const string SolRing = "00000000-0000-0000-0000-0000000000a1";
    private const string Krenko = "00000000-0000-0000-0000-0000000000a2";
    private const string Nazgul = "00000000-0000-0000-0000-0000000000a3";
    private const string Delver = "00000000-0000-0000-0000-0000000000a4";
    private const string Percent = "00000000-0000-0000-0000-0000000000a5";

    [Fact]
    public async Task APrintingIsFoundBySetAndCollectorNumberIgnoringTheSetCase()
    {
        using var fixture = Catalog();

        var found = await new SqliteDeckCardCatalog(fixture.Paths).FindPrintingAsync("cmm", "214");

        Assert.NotNull(found);
        Assert.Equal(("Sol Ring", SolRing, "CMM", "214"), (found.Card.Name, found.Card.OracleId, found.Printing.SetCode, found.Printing.CollectorNumber));
        Assert.Equal(Guid.Parse("10000000-0000-0000-0000-0000000000b2"), found.Printing.ScryfallId);
        Assert.Equal(1m, found.Card.ManaValue);
    }

    [Fact]
    public async Task AnUnknownPrintingIsNotFound()
    {
        using var fixture = Catalog();

        Assert.Null(await new SqliteDeckCardCatalog(fixture.Paths).FindPrintingAsync("CMM", "999"));
    }

    [Fact]
    public async Task ANameFindsTheCardInItsLatestPrintingAndKnowsItCanBeACommander()
    {
        using var fixture = Catalog();

        var found = await new SqliteDeckCardCatalog(fixture.Paths).FindByNameAsync("krenko, mob boss");

        Assert.NotNull(found);
        Assert.Equal(("Krenko, Mob Boss", "R", true), (found.Card.Name, found.Card.ColorIdentity, found.Card.IsPossibleCommander));
        Assert.Equal("RVR", found.Printing.SetCode);
    }

    [Fact]
    public async Task ANameFindsTheCardInItsCheapestPrinting()
    {
        using var fixture = Catalog();
        fixture.InsertPrinting(SolRing, "10000000-0000-0000-0000-0000000000c1", "SLD", "1", "2024-05-01", priceEur: null, priceUsd: null);
        fixture.InsertPrinting(SolRing, "10000000-0000-0000-0000-0000000000c2", "PLST", "2", "2022-01-01", priceEur: "12.50");
        fixture.InsertPrinting(SolRing, "10000000-0000-0000-0000-0000000000c3", "C20", "3", "2020-04-17", priceEur: "2.50");
        fixture.InsertPrinting(SolRing, "10000000-0000-0000-0000-0000000000c4", "C19", "4", "2019-08-23", priceUsd: "0.90");

        var found = await new SqliteDeckCardCatalog(fixture.Paths).FindByNameAsync("Sol Ring");

        Assert.Equal("C19", found?.Printing.SetCode);
    }

    [Fact]
    public async Task NamesMatchWithoutAccentsAndBySingleFace()
    {
        using var fixture = Catalog();
        var catalog = new SqliteDeckCardCatalog(fixture.Paths);

        Assert.Equal("Nazgûl", (await catalog.FindByNameAsync("Nazgul"))?.Card.Name);
        Assert.Equal("Delver of Secrets // Insectile Aberration", (await catalog.FindByNameAsync("Delver of Secrets"))?.Card.Name);
    }

    [Theory]
    [InlineData("Sol%")]
    [InlineData("_ol Ring")]
    [InlineData("Banana")]
    public async Task OnlyExactNamesAreFoundAndWildcardsAreLiteral(string name)
    {
        using var fixture = Catalog();

        Assert.Null(await new SqliteDeckCardCatalog(fixture.Paths).FindByNameAsync(name));
    }

    [Fact]
    public async Task ACardWithoutAnyPrintingIsNotFound()
    {
        using var fixture = Catalog();

        Assert.Null(await new SqliteDeckCardCatalog(fixture.Paths).FindByNameAsync("100% Unprinted"));
    }

    private static SearchStorageFixture Catalog()
    {
        var fixture = new SearchStorageFixture();
        fixture.Initialize();
        fixture.InsertCard(SolRing, "Sol Ring", "sol ring", "", false, "Artifact", manaValue: 1);
        fixture.InsertCard(Krenko, "Krenko, Mob Boss", "krenko, mob boss", "R", true, "Legendary Creature — Goblin Warrior");
        fixture.InsertCard(Nazgul, "Nazgûl", "nazgul", "B", false, "Creature — Wraith Knight");
        fixture.InsertCard(Delver, "Delver of Secrets // Insectile Aberration", "delver of secrets // insectile aberration", "U", false, "Creature — Human Wizard // Creature — Human Insect");
        fixture.InsertCard(Percent, "100% Unprinted", "100% unprinted", "", false);
        fixture.InsertPrinting(SolRing, "10000000-0000-0000-0000-0000000000b1", "C21", "263", "2021-04-23");
        fixture.InsertPrinting(SolRing, "10000000-0000-0000-0000-0000000000b2", "CMM", "214", "2023-08-04");
        fixture.InsertPrinting(Krenko, "10000000-0000-0000-0000-0000000000b3", "M13", "141", "2012-07-13");
        fixture.InsertPrinting(Krenko, "10000000-0000-0000-0000-0000000000b4", "RVR", "125", "2024-01-12");
        fixture.InsertPrinting(Nazgul, "10000000-0000-0000-0000-0000000000b5", "LTR", "100", "2023-06-23");
        fixture.InsertPrinting(Delver, "10000000-0000-0000-0000-0000000000b6", "ISD", "51", "2011-09-30");
        return fixture;
    }
}
