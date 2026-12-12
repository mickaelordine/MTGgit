using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief The printing the app picks on its own is the cheapest one (round 11, R5).
public sealed class CheapestPrintingTests
{
    [Fact]
    public void TheCheapestPrintingIsTheOneWithTheLowestEuroPrice()
    {
        var newest = Printing("CMM", new CardPrice(1.50m, 0.10m));
        var cheapest = Printing("C21", new CardPrice(0.40m, 2.00m));

        Assert.Same(cheapest, CheapestPrinting.Of([newest, cheapest]));
    }

    [Fact]
    public void APrintingWithoutAEuroPriceIsComparedByItsDollarPrice()
    {
        var euro = Printing("CMM", new CardPrice(1.00m, null));
        var dollar = Printing("C21", new CardPrice(null, 0.50m));

        Assert.Same(dollar, CheapestPrinting.Of([euro, dollar]));
    }

    [Fact]
    public void APrintingWithoutAnyPriceComesAfterThePricedOnes()
    {
        var unpriced = Printing("SLD", CardPrice.None);
        var priced = Printing("C21", new CardPrice(99m, null));

        Assert.Same(priced, CheapestPrinting.Of([unpriced, priced]));
    }

    [Fact]
    public void EqualPricesAndNoPricesKeepTheNewestPrintingFirst()
    {
        var newest = Printing("CMM", new CardPrice(1m, null));
        var older = Printing("C21", new CardPrice(1m, null));
        var unpricedNewest = Printing("SLD", CardPrice.None);
        var unpricedOlder = Printing("PLST", CardPrice.None);

        Assert.Same(newest, CheapestPrinting.Of([newest, older]));
        Assert.Same(unpricedNewest, CheapestPrinting.Of([unpricedNewest, unpricedOlder]));
    }

    [Fact]
    public void ACardWithoutPrintingsHasNoCheapestPrinting()
    {
        Assert.Null(CheapestPrinting.Of([]));
    }

    private static CardPrinting Printing(string setCode, CardPrice price) =>
        new(Guid.NewGuid(), setCode, setCode + " set", "1", new DateOnly(2023, 1, 1), null, null, price);
}
