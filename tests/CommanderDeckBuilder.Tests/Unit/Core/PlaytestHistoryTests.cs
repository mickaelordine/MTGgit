using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Action log, undo and restart (#21 steps 7 and 10).
public sealed class PlaytestHistoryTests
{
    // Suite: action log
    [Fact]
    public void DrawingLogsTheTurnAndTheCardDrawn()
    {
        var game = KeptGame();
        var top = game.Library[0].Card.Name;

        var drawn = game.Draw();

        Assert.Equal($"Turn 1: drew {top}", drawn.Log[^1]);
    }

    [Fact]
    public void EveryActionLogsOneLineAndUndoesInOneStep()
    {
        var game = NewGame();
        var steps = new Func<PlaytestState, PlaytestState>[]
        {
            state => state.StartGame(),
            state => state.Mulligan(),
            state => state.KeepHand([state.Hand[0].InstanceId]),
            state => state.MoveCard(state.Hand[0].InstanceId, PlaytestZone.Battlefield),
            state => state.Tap(state.Battlefield[0].InstanceId),
            state => state.AddCounter(state.Battlefield[0].InstanceId, "+1/+1", 1),
            state => state.CreateToken("Goblin", "1/1", 2),
            state => state.NextTurn(),
            state => state.Mill(2),
            state => state.ShuffleLibrary(),
            state => state.ChangeLife(-3),
            state => state.Draw(),
            state => state.Scry(top: [state.Library[0].InstanceId], bottom: [state.Library[1].InstanceId]),
            state => state.TakeFromLibrary(state.Library[0].InstanceId, PlaytestZone.Hand),
            state => state.Untap(state.Battlefield[0].InstanceId),
            state => state.ToggleFaceDown(state.Battlefield[0].InstanceId),
            state => state.UntapAll(),
            state => state.PlaceOnBattlefield(state.Hand[0].InstanceId, new PlaytestPoint(400, 300)),
            state => state.PlaceOnBattlefield(state.Battlefield[0].InstanceId, new PlaytestPoint(10, 10)),
            state => state.TidyUpBattlefield(),
        };

        foreach (var step in steps)
        {
            var next = step(game);
            Assert.Equal(game.Log.Count + 1, next.Log.Count);
            Assert.Same(game, next.Undo());
            game = next;
        }

        Assert.Contains("Turn 2: next turn", game.Log);
        Assert.Contains("Turn 2: life 17 (-3)", game.Log);
    }

    // Suite: undo
    [Fact]
    public void UndoRestoresThePreviousState()
    {
        var game = KeptGame();

        Assert.Same(game, game.Draw().Undo());
    }

    // verification
    [Fact]
    public void NActionsThenNUndosReturnToTheInitialState()
    {
        var initial = NewGame();
        var game = initial.StartGame().Mulligan();
        game = game.KeepHand([game.Hand[2].InstanceId]).NextTurn().Mill(3).CreateToken("Goblin", "1/1", 1).ChangeLife(5);

        for (var undo = 0; undo < 8; undo++)
        {
            game = game.Undo();
        }

        Assert.Same(initial, game);
    }

    [Fact]
    public void UndoBeforeAnyActionChangesNothing()
    {
        var game = NewGame();

        Assert.Same(game, game.Undo());
    }

    [Fact]
    public void AWarningLastsOnlyUntilTheNextAction()
    {
        var game = PlaytestState.New(PlaytestCards.Distinct(2), [], seed: 1).Draw(5);

        Assert.NotNull(game.Warning);
        Assert.Null(game.ChangeLife(1).Warning);
    }

    // Suite: restart
    [Fact]
    public void RestartingStartsTheSameDeckAgainWithAnotherOrder()
    {
        var game = KeptGame().NextTurn().ChangeLife(-5);

        var restarted = game.Restart(seed: 99);

        Assert.Equal((0, 20, PlaytestPhase.Mulligan, 99), (restarted.Turn, restarted.Life, restarted.Phase, restarted.Seed));
        Assert.Equal(60, restarted.Library.Count);
        Assert.Empty(restarted.Log);
        Assert.NotEqual(Ids(NewGame().Library), Ids(restarted.Library));
        Assert.Equal(Ids(NewGame().Library).Order(), Ids(restarted.Library).Order());
    }

    // verification
    [Fact]
    public void RestartingKeepsTheCommanderInTheCommandZone()
    {
        var game = PlaytestState.New(PlaytestCards.Distinct(99), [PlaytestCards.Card("Krenko, Mob Boss")], seed: 5).StartGame().KeepHand([]);
        var cast = game.MoveCard(game.Command[0].InstanceId, PlaytestZone.Battlefield);

        var restarted = cast.Restart(seed: 6);

        Assert.Equal(["Krenko, Mob Boss"], restarted.Command.Select(card => card.Card.Name));
        Assert.Equal(40, restarted.Life);
    }

    private static PlaytestState NewGame() => PlaytestState.New(PlaytestCards.Distinct(60), [], seed: 51);

    private static PlaytestState KeptGame() => NewGame().StartGame().KeepHand([]);

    private static int[] Ids(IEnumerable<PlaytestCard> cards) => cards.Select(card => card.InstanceId).ToArray();
}
