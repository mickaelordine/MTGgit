using System.Runtime.CompilerServices;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;

namespace CommanderDeckBuilder.Tests;

/// \brief The mana costs of the deck's cards, read from the local catalog (round 13, slice 1).
public sealed class CardManaCostSourceTests
{
    [Fact]
    public async Task TheCatalogGivesTheManaCostOfEachAskedCard()
    {
        using var fixture = new SearchStorageFixture();
        await ImportAsync(fixture, Card("oracle-ring", "Sol Ring", "{1}"), Card("oracle-titan", "Primeval Titan", "{4}{G}{G}"), Card("oracle-other", "Other", "{R}"));

        var costs = await new SqliteCardManaCostSource(fixture.Paths).GetManaCostsAsync(["oracle-ring", "oracle-titan", "oracle-missing"]);

        Assert.Equal(2, costs.Count);
        Assert.Equal("{1}", costs["oracle-ring"]);
        Assert.Equal("{4}{G}{G}", costs["oracle-titan"]);
    }

    [Fact]
    public async Task NoCardsAskedGiveNoCosts()
    {
        using var fixture = new SearchStorageFixture();
        await ImportAsync(fixture);

        Assert.Empty(await new SqliteCardManaCostSource(fixture.Paths).GetManaCostsAsync([]));
    }

    [Fact]
    public async Task TheCatalogGivesTheManaEachCardCanProduce()
    {
        using var fixture = new SearchStorageFixture();
        var json = """
            [
              { "oracle_id": "oracle-sea", "name": "Tropical Island", "type_line": "Land", "id": "p-1", "produced_mana": ["G", "U"] },
              { "oracle_id": "oracle-sea", "name": "Tropical Island", "type_line": "Land", "id": "p-2", "produced_mana": ["G", "U"] },
              { "oracle_id": "oracle-bolt", "name": "Lightning Bolt", "type_line": "Instant", "id": "p-3" }
            ]
            """;
        var entries = new List<ScryfallCatalogEntry>();
        await foreach (var document in ScryfallBulkParser.ReadAsync(new System.IO.MemoryStream(System.Text.Encoding.UTF8.GetBytes(json))))
        {
            entries.Add(ScryfallCardMapper.Map(document));
        }

        await ImportAsync(fixture, [.. entries]);
        var source = new SqliteCardManaCostSource(fixture.Paths);
        var produced = await source.GetProducedManaAsync(["oracle-sea", "oracle-bolt"]);

        Assert.Equal("UG", Assert.Single(produced).Value);
        await ImportAsync(fixture); // a new snapshot replaces the old one
        Assert.Empty(await source.GetProducedManaAsync(["oracle-sea"]));
    }

    [Fact]
    public void ADoubleFacedCardTakesTheManaCostOfItsFrontFace()
    {
        var source = new ScryfallCardDocument
        {
            OracleId = "oracle-delver", Name = "Delver of Secrets // Insectile Aberration", Layout = "transform",
            TypeLine = "Creature — Human Wizard // Creature — Human Insect", ScryfallId = "card-delver", SetCode = "isd", SetName = "Innistrad", CollectorNumber = "51", Rarity = "common",
            Faces = [new ScryfallFaceDocument { Name = "Delver of Secrets", ManaCost = "{U}" }, new ScryfallFaceDocument { Name = "Insectile Aberration", ManaCost = "" }],
        };

        Assert.Equal("{U}", ScryfallCardMapper.Map(source).OracleCard.ManaCost);
    }

    private static ScryfallCatalogEntry Card(string oracleId, string name, string manaCost) => ScryfallCardMapper.Map(Document(oracleId, name, manaCost));

    private static ScryfallCardDocument Document(string oracleId, string name, string? manaCost) => new()
    {
        OracleId = oracleId,
        Name = name,
        Layout = "normal",
        ManaCost = manaCost,
        TypeLine = "Artifact",
        ScryfallId = "card-" + oracleId,
        SetCode = "abc",
        SetName = "Example",
        CollectorNumber = "1",
        Rarity = "common",
        PriceEur = 1m,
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
}
