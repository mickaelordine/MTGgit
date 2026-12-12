using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Inside every group the cards can be ordered by mana value, name or price, ascending or descending (round 9, R3).
public sealed class DeckCardOrderTests
{
    private static readonly Dictionary<string, decimal> Prices = new()
    {
        ["p-craterhoof"] = 24.5m,
        ["p-llanowar"] = 0.3m,
        ["p-birds"] = 9m,
    };

    [Fact]
    public void TheDefaultOrderIsManaValueAscending()
    {
        Assert.Equal(new DeckCardSort(DeckCardOrder.ManaValue, Descending: false), DeckCardSort.Default);
        Assert.Equal(["Birds of Paradise", "Elvish Mystic", "Llanowar Elves", "Craterhoof Behemoth"], Creatures(DeckCardSort.Default));
    }

    [Fact]
    public void ManaValueDescendingPutsTheExpensiveSpellsFirstThenNames()
    {
        Assert.Equal(
            ["Craterhoof Behemoth", "Birds of Paradise", "Elvish Mystic", "Llanowar Elves"],
            Creatures(new DeckCardSort(DeckCardOrder.ManaValue, Descending: true)));
    }

    [Theory]
    [InlineData(false, new[] { "Birds of Paradise", "Craterhoof Behemoth", "Elvish Mystic", "Llanowar Elves" })]
    [InlineData(true, new[] { "Llanowar Elves", "Elvish Mystic", "Craterhoof Behemoth", "Birds of Paradise" })]
    public void NameOrderIsAlphabeticalEitherWay(bool descending, string[] expected)
    {
        Assert.Equal(expected, Creatures(new DeckCardSort(DeckCardOrder.Name, descending)));
    }

    [Theory]
    [InlineData(false, new[] { "Llanowar Elves", "Birds of Paradise", "Craterhoof Behemoth", "Elvish Mystic" })]
    [InlineData(true, new[] { "Craterhoof Behemoth", "Birds of Paradise", "Llanowar Elves", "Elvish Mystic" })]
    public void PriceOrderPutsCardsWithoutAPriceLastEitherWay(bool descending, string[] expected)
    {
        Assert.Equal(expected, Creatures(new DeckCardSort(DeckCardOrder.Price, descending)));
    }

    [Fact]
    public void WithoutPricesThePriceOrderFallsBackToNames()
    {
        var groups = new DeckViewProjection().GetGroups(Deck(), tagsEnabled: false, new DeckCardSort(DeckCardOrder.Price, Descending: true));

        Assert.Equal(
            ["Birds of Paradise", "Craterhoof Behemoth", "Elvish Mystic", "Llanowar Elves"],
            groups.Single(group => group.Name == "Creature").Entries.Select(entry => entry.CardName));
    }

    [Fact]
    public void TheOrderAppliesToTagGroupsToo()
    {
        var groups = new DeckViewProjection().GetGroups(Deck(), tagsEnabled: true, new DeckCardSort(DeckCardOrder.Name, Descending: true), Price);

        Assert.Equal(["Llanowar Elves", "Elvish Mystic", "Birds of Paradise"], groups.Single(group => group.Name == "#ramp").Entries.Select(entry => entry.CardName));
    }

    private static string[] Creatures(DeckCardSort sort) =>
        new DeckViewProjection().GetGroups(Deck(), tagsEnabled: false, sort, Price)
            .Single(group => group.Name == "Creature").Entries.Select(entry => entry.CardName).ToArray();

    private static decimal? Price(DeckCardEntry entry) =>
        Prices.TryGetValue(entry.SelectedPrintingScryfallId, out var price) ? price : null;

    private static Deck Deck()
    {
        var deck = Core.Deck.Create(new DeckCommander("Omnath", ColorIdentity.Parse("G")));
        deck.AddCard("o-craterhoof", "p-craterhoof", DeckZone.Mainboard, ["#Wincon"], new OracleCard("Craterhoof Behemoth", "Creature", ColorIdentity.Parse("G"), 8));
        deck.AddCard("o-llanowar", "p-llanowar", DeckZone.Mainboard, ["#Ramp"], new OracleCard("Llanowar Elves", "Creature", ColorIdentity.Parse("G"), 1));
        deck.AddCard("o-birds", "p-birds", DeckZone.Mainboard, ["#Ramp"], new OracleCard("Birds of Paradise", "Creature", ColorIdentity.Parse("G"), 1));
        deck.AddCard("o-mystic", "p-mystic", DeckZone.Mainboard, ["#Ramp"], new OracleCard("Elvish Mystic", "Creature", ColorIdentity.Parse("G"), 1));
        return deck;
    }
}
