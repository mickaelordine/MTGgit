using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Acting on many battlefield cards at once: the rectangle that selects them and the group action
/// (#21 feedback, slice 13).
public sealed class PlaytestGroupTests
{

    // Suite: group actions and the selection rectangle (Core)
    [Fact]
    public void AGroupActionIsOneLogLineAndOneUndoStep()
    {
        var game = KeptGame();
        var ids = game.Hand.Take(3).Select(card => card.InstanceId).ToArray();

        var moved = game.Together(ids, (state, id) => state.MoveCard(id, PlaytestZone.Graveyard));

        Assert.Equal(3, moved.Graveyard.Count);
        Assert.Equal(game.Log.Count + 1, moved.Log.Count);
        Assert.Equal(3, moved.Log[^1].Split("; ").Length);
        Assert.Same(game, moved.Undo());
    }

    [Fact]
    public void AGroupActionThatChangesNoCardChangesNothing()
    {
        var game = KeptGame();
        var ids = game.Hand.Take(2).Select(card => card.InstanceId).ToArray();

        Assert.Same(game, game.Together(ids, (state, id) => state));
    }

    private static PlaytestState KeptGame() => PlaytestState.New(PlaytestCards.Distinct(60), [], seed: 3).StartGame().KeepHand([]);

    [Fact]
    public void ARectangleTouchesTheCardsItCrosses()
    {
        var card = new PlaytestPoint(100, 100);

        Assert.True(PlaytestTable.Touches(card, tapped: false, new PlaytestPoint(150, 200), new PlaytestPoint(400, 400)));
        Assert.False(PlaytestTable.Touches(card, tapped: false, new PlaytestPoint(200, 100), new PlaytestPoint(400, 400)));
        Assert.True(PlaytestTable.Touches(card, tapped: true, new PlaytestPoint(400, 400), new PlaytestPoint(200, 100)));
    }

    // verification
    [Fact]
    public void AGroupActionOnNoCardsChangesNothing()
    {
        var game = KeptGame();

        Assert.Same(game, game.Together([], (state, id) => state.Tap(id)));
    }
}
