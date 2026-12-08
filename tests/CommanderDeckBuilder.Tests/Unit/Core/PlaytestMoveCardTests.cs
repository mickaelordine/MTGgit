using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Moving cards between zones (#21 step 3).
public sealed class PlaytestMoveCardTests
{
    // Suite: moveCard
    [Fact]
    public void PlayingACardFromTheHandPutsItOnTheBattlefield()
    {
        var game = KeptGame();
        var card = game.Hand[0];

        var moved = game.MoveCard(card.InstanceId, PlaytestZone.Battlefield);

        Assert.DoesNotContain(card, moved.Hand);
        Assert.Equal([card.InstanceId], Ids(moved.Battlefield));
    }

    [Fact]
    public void ACardPutIntoTheGraveyardOrExileGoesOnTop()
    {
        var game = KeptGame();

        var moved = game
            .MoveCard(game.Hand[0].InstanceId, PlaytestZone.Graveyard)
            .MoveCard(game.Hand[1].InstanceId, PlaytestZone.Graveyard)
            .MoveCard(game.Hand[2].InstanceId, PlaytestZone.Exile);

        Assert.Equal([game.Hand[1].InstanceId, game.Hand[0].InstanceId], Ids(moved.Graveyard));
        Assert.Equal([game.Hand[2].InstanceId], Ids(moved.Exile));
    }

    [Fact]
    public void ACardCanGoOnTopOrAtTheBottomOfTheLibrary()
    {
        var game = KeptGame();

        var moved = game
            .MoveCard(game.Hand[0].InstanceId, PlaytestZone.Library, PlaytestPosition.Top)
            .MoveCard(game.Hand[1].InstanceId, PlaytestZone.Library, PlaytestPosition.Bottom);

        Assert.Equal(game.Hand[0].InstanceId, moved.Library[0].InstanceId);
        Assert.Equal(game.Hand[1].InstanceId, moved.Library[^1].InstanceId);
    }

    [Fact]
    public void MovingACardThatIsNotInTheGameIsAnError()
    {
        Assert.Throws<ArgumentException>(() => KeptGame().MoveCard(999, PlaytestZone.Hand));
    }

    [Fact]
    public void ACardReturnedToTheHandJoinsTheEndOfTheHand()
    {
        var game = KeptGame();
        var top = game.Library[0];

        var moved = game.MoveCard(top.InstanceId, PlaytestZone.Hand);

        Assert.Equal(top, moved.Hand[^1]);
        Assert.Equal(8, moved.Hand.Count);
    }

    [Fact]
    public void TheCommanderCanBeCastAndReturnToTheCommandZone()
    {
        var game = PlaytestState.New(PlaytestCards.Distinct(99), [PlaytestCards.Card("Krenko, Mob Boss")], seed: 4).StartGame().KeepHand([]);
        var commander = game.Command[0];

        var cast = game.MoveCard(commander.InstanceId, PlaytestZone.Battlefield);
        var returned = cast.MoveCard(commander.InstanceId, PlaytestZone.Command);

        Assert.Empty(cast.Command);
        Assert.Equal([commander.InstanceId], Ids(returned.Command));
        Assert.Empty(returned.Battlefield);
    }

    // verification
    [Fact]
    public void NoCardIsEverInTwoZonesAndTheCountNeverChanges()
    {
        var game = KeptGame();
        var random = new PlaytestRandom(3);
        var zones = Enum.GetValues<PlaytestZone>();
        for (var step = 0; step < 200; step++)
        {
            var all = AllCards(game);
            (var pick, random) = random.NextBelow(all.Length);
            (var zone, random) = random.NextBelow(zones.Length);
            (var bottom, random) = random.NextBelow(2);
            game = game.MoveCard(all[pick].InstanceId, zones[zone], bottom == 1 ? PlaytestPosition.Bottom : PlaytestPosition.Top);

            Assert.Equal(60, AllCards(game).Length);
            Assert.Equal(60, AllCards(game).Select(card => card.InstanceId).Distinct().Count());
        }
    }

    [Fact]
    public void ACardCanMoveWithinItsOwnZone()
    {
        var game = KeptGame();
        var top = game.Library[0];

        var moved = game.MoveCard(top.InstanceId, PlaytestZone.Library, PlaytestPosition.Bottom);

        Assert.Equal(top, moved.Library[^1]);
        Assert.Equal(game.Library.Count, moved.Library.Count);
    }

    private static PlaytestState KeptGame() => PlaytestState.New(PlaytestCards.Distinct(60), [], seed: 21).StartGame().KeepHand([]);

    private static int[] Ids(IEnumerable<PlaytestCard> cards) => cards.Select(card => card.InstanceId).ToArray();

    private static PlaytestCard[] AllCards(PlaytestState game) =>
        Enum.GetValues<PlaytestZone>().SelectMany(game.Cards).ToArray();
}
