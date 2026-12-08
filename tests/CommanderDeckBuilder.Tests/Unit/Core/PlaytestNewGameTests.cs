using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief A deck becomes a playtest game: one instance per copy, shuffled by seed (#21 step 1).
public sealed class PlaytestNewGameTests
{
    // Suite: PlaytestRandom
    [Fact]
    public void TheSameSeedGivesTheSameSequence()
    {
        Assert.Equal(Sequence(new PlaytestRandom(42)), Sequence(new PlaytestRandom(42)));
    }

    [Fact]
    public void DifferentSeedsGiveDifferentSequences()
    {
        Assert.NotEqual(Sequence(new PlaytestRandom(1)), Sequence(new PlaytestRandom(2)));
    }

    // verification
    [Fact]
    public void ANumberBelowAMaximumStaysInRange()
    {
        var values = Sequence(new PlaytestRandom(7), max: 3, count: 300);

        Assert.All(values, value => Assert.InRange(value, 0, 2));
        Assert.Equal([0, 1, 2], values.Distinct().Order());
    }

    // Suite: new game
    [Fact]
    public void ASixtyCardDeckGivesSixtyInstancesWithUniqueIds()
    {
        var game = PlaytestState.New(PlaytestCards.Distinct(60), [], seed: 1);

        Assert.Equal(60, game.Library.Count);
        Assert.Equal(60, game.Library.Select(card => card.InstanceId).Distinct().Count());
    }

    [Fact]
    public void DifferentSeedsShuffleTheLibraryDifferently()
    {
        var first = PlaytestState.New(PlaytestCards.Distinct(60), [], seed: 1);
        var second = PlaytestState.New(PlaytestCards.Distinct(60), [], seed: 2);

        Assert.NotEqual(Names(first.Library), Names(second.Library));
        Assert.NotEqual(Names(PlaytestCards.Distinct(60)), Names(first.Library));
    }

    [Fact]
    public void TheCommanderStartsInTheCommandZoneAndNeverInTheLibrary()
    {
        var commander = PlaytestCards.Card("Krenko, Mob Boss", "Legendary Creature — Goblin Warrior");

        var game = PlaytestState.New(PlaytestCards.Distinct(99), [commander], seed: 3);

        Assert.Equal(["Krenko, Mob Boss"], Names(game.Command));
        Assert.DoesNotContain("Krenko, Mob Boss", Names(game.Library));
        Assert.Equal(99, game.Library.Count);
    }

    [Fact]
    public void ADeckPlaysItsMainboardCopiesAndItsCommanderButNotItsSideboardOrConsidering()
    {
        var deck = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));
        deck.AddCard("krenko", "krenko-print", DeckZone.Commander, oracleCard: new OracleCard("Krenko, Mob Boss", "Legendary Creature — Goblin", ColorIdentity.Parse("R"), 4));
        deck.AddCard("mountain", "mountain-print", DeckZone.Mainboard, oracleCard: new OracleCard("Mountain", "Basic Land — Mountain", ColorIdentity.Parse("C")));
        deck.AddCopies("mountain-print", 2);
        deck.AddCard("bolt", "bolt-print", DeckZone.Mainboard, oracleCard: new OracleCard("Lightning Bolt", "Instant", ColorIdentity.Parse("R"), 1));
        deck.AddCard("shock", "shock-print", DeckZone.Sideboard, oracleCard: new OracleCard("Shock", "Instant", ColorIdentity.Parse("R"), 1));
        deck.AddCard("guttersnipe", "guttersnipe-print", DeckZone.Considering, oracleCard: new OracleCard("Guttersnipe", "Creature — Goblin Shaman", ColorIdentity.Parse("R"), 3));

        var game = PlaytestState.FromDeck(deck, seed: 5);

        Assert.Equal(["Lightning Bolt", "Mountain", "Mountain", "Mountain"], Names(game.Library).Order());
        Assert.Equal(["Krenko, Mob Boss"], Names(game.Command));
        Assert.Equal("mountain-print", game.Library.First(card => card.Card.Name == "Mountain").Card.PrintingId);
    }

    // verification
    [Fact]
    public void ANewGameIsInTheMulliganPhaseAtTurnZeroWithItsFormatsLife()
    {
        var commanderGame = PlaytestState.New(PlaytestCards.Distinct(99), [PlaytestCards.Card("Krenko, Mob Boss", "Legendary Creature")], seed: 1);
        var sixtyCardGame = PlaytestState.New(PlaytestCards.Distinct(60), [], seed: 1);

        Assert.Equal((40, 0, 0, PlaytestPhase.Mulligan), (commanderGame.Life, commanderGame.Turn, commanderGame.Mulligans, commanderGame.Phase));
        Assert.Equal(20, sixtyCardGame.Life);
        Assert.Empty(sixtyCardGame.Hand);
        Assert.Equal(1, sixtyCardGame.Seed);
    }

    [Fact]
    public void TheSameSeedShufflesTheLibraryInTheSameOrder()
    {
        var first = PlaytestState.New(PlaytestCards.Distinct(60), [], seed: 9);
        var second = PlaytestState.New(PlaytestCards.Distinct(60), [], seed: 9);

        Assert.Equal(Names(first.Library), Names(second.Library));
    }

    private static int[] Sequence(PlaytestRandom random, int max = 1_000_000, int count = 20)
    {
        var values = new int[count];
        for (var index = 0; index < count; index++)
        {
            (values[index], random) = random.NextBelow(max);
        }

        return values;
    }

    private static string[] Names(IEnumerable<PlaytestCard> cards) => cards.Select(card => card.Card.Name).ToArray();

    private static string[] Names(IEnumerable<PlaytestCardInfo> cards) => cards.Select(card => card.Name).ToArray();
}
