using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief The price of a deck: every copy at the price of its printing (round 6, R7).
public sealed class DeckPriceTests
{
    [Fact]
    public void TheDeckPriceSumsEveryCopyPerCurrency()
    {
        var total = DeckPrice.Of([(1, new CardPrice(1.20m, 1.50m)), (10, new CardPrice(0.10m, 0.25m))]);

        Assert.Equal((2.20m, 4.00m, 0), (total.Eur, total.Usd, total.CardsWithoutPrice));
    }

    [Fact]
    public void CardsWithoutAEuroPriceAreCounted()
    {
        var total = DeckPrice.Of([(1, new CardPrice(null, 3m)), (2, CardPrice.None), (1, new CardPrice(1m, null))]);

        Assert.Equal((1m, 3m, 3), (total.Eur, total.Usd, total.CardsWithoutPrice));
    }

    [Fact]
    public void TheDeckBeingPlayedIsTheCommanderAndTheMainboard()
    {
        var deck = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));
        deck.AddCard("o-krenko", "p-krenko", DeckZone.Commander, oracleCard: new OracleCard("Krenko, Mob Boss", "Legendary Creature", ColorIdentity.Parse("R")));
        deck.AddCard("o-ring", "p-ring", DeckZone.Mainboard);
        deck.AddCard("o-bolt", "p-bolt", DeckZone.Sideboard);
        deck.AddCard("o-guide", "p-guide", DeckZone.Considering);
        var prices = new Dictionary<string, CardPrice> { ["p-krenko"] = new(2m, 3m), ["p-ring"] = new(1m, 1m), ["p-bolt"] = new(9m, 9m), ["p-guide"] = new(9m, 9m) };

        var total = DeckPrice.Of(deck, printing => prices[printing]);

        Assert.Equal(["p-krenko", "p-ring"], DeckPrice.PricedEntries(deck).Select(entry => entry.SelectedPrintingScryfallId));
        Assert.Equal((3m, 4m), (total.Eur, total.Usd));
    }

    [Fact]
    public void AnEmptyDeckCostsNothing()
    {
        Assert.Equal(new DeckPrice(0, 0, 0), DeckPrice.Of([]));
    }
}
