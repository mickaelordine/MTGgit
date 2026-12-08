using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;

namespace CommanderDeckBuilder.Tests;

/// \brief The tokens a deck can make, kept from the Scryfall bulk data (#21 feedback, slice 10a).
public sealed class DeckTokenCatalogTests
{
    // Suite: reading Scryfall
    [Fact]
    public async Task TheParserReadsTheTokensACardCanMake()
    {
        var card = await ParseOneAsync("""
            {
              "oracle_id": "oracle-krenko", "name": "Krenko, Mob Boss", "layout": "normal", "type_line": "Legendary Creature — Goblin Warrior",
              "id": "card-krenko", "set": "m13", "set_name": "Magic 2013", "collector_number": "139", "rarity": "rare",
              "all_parts": [
                { "object": "related_card", "id": "card-krenko", "component": "combo_piece", "name": "Krenko, Mob Boss", "type_line": "Legendary Creature — Goblin Warrior" },
                { "object": "related_card", "id": "token-goblin", "component": "token", "name": "Goblin", "type_line": "Token Creature — Goblin" }
              ]
            }
            """);

        var part = Assert.Single(card.TokenParts);
        Assert.Equal(("token-goblin", "Goblin", "Token Creature — Goblin"), (part.ScryfallId, part.Name, part.TypeLine));
    }

    [Fact]
    public async Task ADoubleFacedTokenIsReadByItsFrontFace()
    {
        var token = await ParseOneAsync("""
            {
              "oracle_id": "oracle-incubator", "name": "Incubator // Phyrexian Token", "layout": "double_faced_token",
              "type_line": "Token Artifact — Incubator // Token Artifact Creature — Phyrexian",
              "id": "token-incubator", "set": "tmom", "set_name": "March of the Machine Tokens", "collector_number": "1", "rarity": "common",
              "card_faces": [
                { "name": "Incubator", "type_line": "Token Artifact — Incubator", "image_uris": { "normal": "https://cards.example.test/incubator.jpg" } },
                { "name": "Phyrexian Token", "type_line": "Token Artifact Creature — Phyrexian", "power": "0", "toughness": "0" }
              ]
            }
            """);

        Assert.Equal(
            new ScryfallTokenRecord("token-incubator", "Incubator", "Token Artifact — Incubator", null, "https://cards.example.test/incubator.jpg"),
            ScryfallCardMapper.MapToken(token));
    }

    [Fact]
    public async Task TheCatalogNamesATokenAsItsObjectDoes()
    {
        using var fixture = new SearchStorageFixture();
        await ImportAsync(fixture,
            ScryfallCardMapper.Map(CardDocument("oracle-brood", "Brood Monitor", new ScryfallRelatedPart("token-dfc", "Eldrazi Spawn // Eldrazi Scion", "Token Creature — Eldrazi Spawn"))),
            new ScryfallTokenRecord("token-dfc", "Eldrazi Spawn", "Token Creature — Eldrazi Spawn", "0/1", null));

        var token = Assert.Single(await new SqliteDeckTokenCatalog(fixture.Paths).FindTokensAsync(["oracle-brood"]));

        Assert.Equal("Eldrazi Spawn", token.Name);
    }

    [Fact]
    public async Task NoCardsMakeNoTokens()
    {
        using var fixture = new SearchStorageFixture();
        await ImportAsync(fixture);

        Assert.Empty(await new SqliteDeckTokenCatalog(fixture.Paths).FindTokensAsync([]));
    }

    private static async Task<ScryfallCardDocument> ParseOneAsync(string json)
    {
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes($"[{json}]"));
        var cards = new List<ScryfallCardDocument>();
        await foreach (var card in ScryfallBulkParser.ReadAsync(stream))
        {
            cards.Add(card);
        }

        return Assert.Single(cards);
    }

    [Fact]
    public async Task TheParserReadsThePowerAndToughness()
    {
        var token = await ParseOneAsync("""
            {
              "oracle_id": "oracle-goblin", "name": "Goblin", "layout": "token", "type_line": "Token Creature — Goblin",
              "power": "1", "toughness": "1",
              "id": "token-goblin", "set": "tm13", "set_name": "Magic 2013 Tokens", "collector_number": "7", "rarity": "common",
              "image_uris": { "normal": "https://cards.example.test/goblin.jpg" }
            }
            """);

        Assert.Equal(("1", "1"), (token.Power, token.Toughness));
    }

    [Fact]
    public void ATokenObjectBecomesATokenRecord()
    {
        var token = TokenDocument("token-goblin", "Goblin", "Token Creature — Goblin", "1", "1");

        Assert.True(ScryfallCardMapper.IsToken(token));
        Assert.Equal(
            new ScryfallTokenRecord("token-goblin", "Goblin", "Token Creature — Goblin", "1/1", "https://cards.example.test/token-goblin.jpg"),
            ScryfallCardMapper.MapToken(token));
    }

    private static ScryfallCardDocument TokenDocument(string scryfallId, string name, string typeLine, string? power, string? toughness) => new()
    {
        OracleId = "oracle-" + scryfallId,
        Name = name,
        Layout = "token",
        TypeLine = typeLine,
        Power = power,
        Toughness = toughness,
        ScryfallId = scryfallId,
        SetCode = "tabc",
        SetName = "Example Tokens",
        CollectorNumber = "1",
        Rarity = "common",
        ImageUriNormal = $"https://cards.example.test/{scryfallId}.jpg",
    };

    private static Task ImportAsync(SearchStorageFixture fixture, params ScryfallCatalogEntry[] entries)
    {
        fixture.Initialize();
        return new ScryfallBulkImporter(fixture.Paths).ImportAsync(Entries(entries), new HashSet<string>(), DateTimeOffset.UnixEpoch);
    }

    private static async IAsyncEnumerable<ScryfallCatalogEntry> Entries(ScryfallCatalogEntry[] entries, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await Task.Yield();
        foreach (var entry in entries)
        {
            yield return entry;
        }
    }

    [Fact]
    public void ADeckCardKeepsTheTokensItCanMake()
    {
        var krenko = CardDocument("oracle-krenko", "Krenko, Mob Boss", new ScryfallRelatedPart("token-goblin", "Goblin", "Token Creature — Goblin"));

        var mapped = ScryfallCardMapper.Map(krenko);

        Assert.Equal([new TokenLinkRecord("oracle-krenko", "token-goblin", "Goblin", "Token Creature — Goblin")], mapped.Tokens);
    }

    private static ScryfallCardDocument CardDocument(string oracleId, string name, params ScryfallRelatedPart[] tokens) => new()
    {
        OracleId = oracleId,
        Name = name,
        Layout = "normal",
        TypeLine = "Creature",
        ScryfallId = "card-" + oracleId,
        SetCode = "abc",
        SetName = "Example Set",
        CollectorNumber = "1",
        Rarity = "rare",
        TokenParts = tokens,
    };

    // Suite: the catalog
    [Fact]
    public async Task TheCatalogFindsTheTokensTheCardsCanMake()
    {
        using var fixture = new SearchStorageFixture();
        await ImportAsync(fixture,
            ScryfallCardMapper.Map(CardDocument("oracle-krenko", "Krenko, Mob Boss", new ScryfallRelatedPart("token-goblin", "Goblin", "Token Creature — Goblin"))),
            ScryfallCardMapper.MapToken(TokenDocument("token-goblin", "Goblin", "Token Creature — Goblin", "1", "1")));

        var tokens = await new SqliteDeckTokenCatalog(fixture.Paths).FindTokensAsync(["oracle-krenko"]);

        Assert.Equal([new DeckToken("Goblin", "Token Creature — Goblin", "1/1", "token-goblin", "https://cards.example.test/token-goblin.jpg")], tokens);
    }

    [Fact]
    public async Task EachDistinctTokenIsListedOnceByName()
    {
        using var fixture = new SearchStorageFixture();
        await ImportAsync(fixture,
            ScryfallCardMapper.Map(CardDocument("oracle-krenko", "Krenko, Mob Boss", new ScryfallRelatedPart("token-goblin-a", "Goblin", "Token Creature — Goblin"))),
            ScryfallCardMapper.Map(CardDocument("oracle-tuktuk", "Tuktuk Rubblefort", new ScryfallRelatedPart("token-treasure", "Treasure", "Token Artifact — Treasure"))),
            ScryfallCardMapper.Map(CardDocument("oracle-legion", "Legion Warboss", new ScryfallRelatedPart("token-goblin-b", "Goblin", "Token Creature — Goblin"))),
            ScryfallCardMapper.MapToken(TokenDocument("token-goblin-a", "Goblin", "Token Creature — Goblin", "1", "1")),
            ScryfallCardMapper.MapToken(TokenDocument("token-goblin-b", "Goblin", "Token Creature — Goblin", "1", "1")));

        var tokens = await new SqliteDeckTokenCatalog(fixture.Paths).FindTokensAsync(["oracle-krenko", "oracle-tuktuk", "oracle-legion"]);

        Assert.Equal(["Goblin", "Treasure"], tokens.Select(token => token.Name));
    }

    [Fact]
    public async Task ATokenWithoutItsObjectStillHasItsNameAndType()
    {
        using var fixture = new SearchStorageFixture();
        await ImportAsync(fixture,
            ScryfallCardMapper.Map(CardDocument("oracle-tuktuk", "Tuktuk Rubblefort", new ScryfallRelatedPart("token-treasure", "Treasure", "Token Artifact — Treasure"))));

        var tokens = await new SqliteDeckTokenCatalog(fixture.Paths).FindTokensAsync(["oracle-tuktuk"]);

        Assert.Equal([new DeckToken("Treasure", "Token Artifact — Treasure", null, "token-treasure", null)], tokens);
    }

    [Fact]
    public async Task ANewImportReplacesTheTokens()
    {
        using var fixture = new SearchStorageFixture();
        var krenko = ScryfallCardMapper.Map(CardDocument("oracle-krenko", "Krenko, Mob Boss", new ScryfallRelatedPart("token-goblin", "Goblin", "Token Creature — Goblin")));
        var goblin = ScryfallCardMapper.MapToken(TokenDocument("token-goblin", "Goblin", "Token Creature — Goblin", "1", "1"));
        await ImportAsync(fixture, krenko, goblin);

        await ImportAsync(fixture, ScryfallCardMapper.Map(CardDocument("oracle-krenko", "Krenko, Mob Boss")));

        Assert.Empty(await new SqliteDeckTokenCatalog(fixture.Paths).FindTokensAsync(["oracle-krenko"]));
    }
}
