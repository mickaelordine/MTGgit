using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Library actions: draw, mill, shuffle, peek, scry, search (#21 step 4).
public sealed class PlaytestLibraryTests
{
    // Suite: draw and mill
    [Fact]
    public void DrawingTakesTheTopCardsIntoTheHand()
    {
        var game = KeptGame();

        var drawn = game.Draw(2);

        Assert.Equal(game.Hand.Concat(game.Library.Take(2)), drawn.Hand);
        Assert.Equal(game.Library.Skip(2), drawn.Library);
        Assert.Null(drawn.Warning);
    }

    [Fact]
    public void DrawingFromAnEmptyLibraryWarnsInsteadOfFailing()
    {
        var game = PlaytestState.New(PlaytestCards.Distinct(3), [], seed: 1);

        var drawn = game.Draw(5);

        Assert.Equal(3, drawn.Hand.Count);
        Assert.Empty(drawn.Library);
        Assert.NotNull(drawn.Warning);
    }

    [Fact]
    public void ADrawThatFindsEnoughCardsClearsAnEarlierWarning()
    {
        var game = PlaytestState.New(PlaytestCards.Distinct(3), [], seed: 1).Draw(5);
        var refilled = game.MoveCard(game.Hand[0].InstanceId, PlaytestZone.Library);

        Assert.Null(refilled.Draw(1).Warning);
    }

    [Fact]
    public void MillingPutsTheTopCardsIntoTheGraveyard()
    {
        var game = KeptGame();

        var milled = game.Mill(3);

        Assert.Equal(game.Library.Take(3).Reverse(), milled.Graveyard);
        Assert.Equal(game.Library.Skip(3), milled.Library);
    }

    // verification
    [Fact]
    public void MillingMoreThanTheLibraryMillsEverything()
    {
        var game = PlaytestState.New(PlaytestCards.Distinct(2), [], seed: 1);

        var milled = game.Mill(5);

        Assert.Empty(milled.Library);
        Assert.Equal(2, milled.Graveyard.Count);
    }

    // Suite: shuffle, peek and scry
    [Fact]
    public void ShufflingTheLibraryChangesItsOrderButKeepsItsCards()
    {
        var game = KeptGame();

        var shuffled = game.ShuffleLibrary();

        Assert.NotEqual(Ids(game.Library), Ids(shuffled.Library));
        Assert.Equal(Ids(game.Library).Order(), Ids(shuffled.Library).Order());
    }

    [Fact]
    public void PeekingShowsTheTopCardsWithoutChangingTheGame()
    {
        var game = KeptGame();

        var top = game.Peek(3);

        Assert.Equal(game.Library.Take(3), top);
        Assert.Equal(53, game.Library.Count);
    }

    [Fact]
    public void ScryKeepsTheChosenOrderOnTopAndSendsTheRestToTheBottom()
    {
        var game = KeptGame();
        var (first, second, third) = (game.Library[0].InstanceId, game.Library[1].InstanceId, game.Library[2].InstanceId);

        var scried = game.Scry(top: [third, first], bottom: [second]);

        Assert.Equal([third, first], Ids(scried.Library.Take(2)));
        Assert.Equal(second, scried.Library[^1].InstanceId);
        Assert.Equal(Ids(game.Library.Skip(3)), Ids(scried.Library.Skip(2).SkipLast(1)));
    }

    [Fact]
    public void ScryingCardsThatAreNotTheTopCardsIsAnError()
    {
        var game = KeptGame();

        Assert.Throws<ArgumentException>(() => game.Scry(top: [game.Library[5].InstanceId], bottom: []));
        Assert.Throws<ArgumentException>(() => game.Scry(top: [game.Library[0].InstanceId, game.Library[0].InstanceId], bottom: []));
    }

    // verification
    [Fact]
    public void TheSameSeedShufflesTheLibraryTheSameWay()
    {
        Assert.Equal(Ids(KeptGame().ShuffleLibrary().Library), Ids(KeptGame().ShuffleLibrary().Library));
    }

    // Suite: search
    [Fact]
    public void SearchingShowsEveryLibraryCardByNameIgnoringCase()
    {
        var game = PlaytestState.New([PlaytestCards.Card("Cultivate"), PlaytestCards.Card("ancient tomb"), PlaytestCards.Card("Bolt")], [], seed: 1);

        var found = game.SearchLibrary();

        Assert.Equal(["ancient tomb", "Bolt", "Cultivate"], found.Select(card => card.Card.Name));
    }

    [Fact]
    public void TakingACardThatIsNotInTheLibraryIsAnError()
    {
        var game = KeptGame();

        Assert.Throws<ArgumentException>(() => game.TakeFromLibrary(game.Hand[0].InstanceId, PlaytestZone.Battlefield));
    }

    [Fact]
    public void TakingACardFoundInASearchMovesItAndShufflesTheLibrary()
    {
        var game = KeptGame();
        var wanted = game.Library[10];

        var taken = game.TakeFromLibrary(wanted.InstanceId, PlaytestZone.Hand);

        Assert.Equal(wanted, taken.Hand[^1]);
        Assert.NotEqual(Ids(game.Library.Remove(wanted)), Ids(taken.Library));
    }

    [Fact]
    public void TakingACardWithoutShufflingKeepsTheLibraryOrder()
    {
        var game = KeptGame();
        var wanted = game.Library[10];

        var taken = game.TakeFromLibrary(wanted.InstanceId, PlaytestZone.Battlefield, shuffle: false);

        Assert.Equal([wanted.InstanceId], Ids(taken.Battlefield));
        Assert.Equal(Ids(game.Library.Remove(wanted)), Ids(taken.Library));
    }

    private static PlaytestState KeptGame() => PlaytestState.New(PlaytestCards.Distinct(60), [], seed: 31).StartGame().KeepHand([]);

    private static int[] Ids(IEnumerable<PlaytestCard> cards) => cards.Select(card => card.InstanceId).ToArray();
}
