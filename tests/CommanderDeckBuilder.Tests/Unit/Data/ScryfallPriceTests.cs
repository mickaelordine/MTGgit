using System.IO;
using System.Text;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;

namespace CommanderDeckBuilder.Tests;

/// \brief Card prices come from the Scryfall bulk data and are kept with each printing (round 6, R7).
public sealed class ScryfallPriceTests
{
    private const string Json = """
        [
          {
            "oracle_id": "11111111-1111-1111-1111-111111111111",
            "name": "Sol Ring",
            "type_line": "Artifact",
            "color_identity": [],
            "id": "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
            "set": "cmm",
            "set_name": "Commander Masters",
            "collector_number": "214",
            "rarity": "uncommon",
            "released_at": "2023-08-04",
            "prices": { "usd": "1.50", "usd_foil": "4.00", "eur": "1.20", "eur_foil": null, "tix": "0.02" }
          },
          {
            "oracle_id": "11111111-1111-1111-1111-111111111111",
            "name": "Sol Ring",
            "type_line": "Artifact",
            "color_identity": [],
            "id": "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
            "set": "pxyz",
            "set_name": "Promo",
            "collector_number": "1",
            "rarity": "uncommon",
            "released_at": "2020-01-01",
            "prices": { "usd": null, "eur": null }
          }
        ]
        """;

    [Fact]
    public async Task TheBulkParserReadsTheEuroAndDollarPrices()
    {
        var cards = await ParseAsync();

        Assert.Equal([(1.20m, 1.50m), ((decimal?)null, (decimal?)null)], cards.Select(card => (card.PriceEur, card.PriceUsd)));
    }

    [Fact]
    public async Task ImportedPricesComeBackWithThePrintings()
    {
        using var fixture = await ImportedAsync();

        var printings = await new PrintingService(fixture.Paths).GetPrintingsForCardAsync(Guid.Parse("11111111-1111-1111-1111-111111111111"));

        Assert.Equal([new CardPrice(1.20m, 1.50m), CardPrice.None], printings.Select(printing => printing.Price));
    }

    [Fact]
    public async Task PricesOfSeveralPrintingsAreReadAtOnce()
    {
        using var fixture = await ImportedAsync();
        var known = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var unpriced = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        var prices = await new PrintingService(fixture.Paths).GetPricesAsync([known, unpriced, Guid.Empty]);

        Assert.Equal(new CardPrice(1.20m, 1.50m), prices[known]);
        Assert.Equal(CardPrice.None, prices[unpriced]);
        Assert.False(prices.ContainsKey(Guid.Empty));
    }

    private static async Task<List<ScryfallCardDocument>> ParseAsync()
    {
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Json));
        var cards = new List<ScryfallCardDocument>();
        await foreach (var card in ScryfallBulkParser.ReadAsync(stream))
        {
            cards.Add(card);
        }

        return cards;
    }

    private static async Task<SearchStorageFixture> ImportedAsync()
    {
        var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var cards = (await ParseAsync()).Select(ScryfallCardMapper.Map).ToArray();
        await new ScryfallBulkImporter(fixture.Paths).ImportAsync(AsAsync(cards), new HashSet<string>(), DateTimeOffset.UnixEpoch);
        return fixture;
    }

    private static async IAsyncEnumerable<MappedScryfallCard> AsAsync(IEnumerable<MappedScryfallCard> cards)
    {
        foreach (var card in cards)
        {
            yield return card;
        }

        await Task.CompletedTask;
    }
}
