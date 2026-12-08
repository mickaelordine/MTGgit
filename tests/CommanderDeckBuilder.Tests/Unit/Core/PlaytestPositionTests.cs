using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Free placement of the cards on the battlefield (#21 follow-up, slice 9).
public sealed class PlaytestPositionTests
{
    // Suite: positions on the battlefield
    [Fact]
    public void ACardPutOntoTheBattlefieldTakesTheFirstFreeSlot()
    {
        var game = KeptGame();

        game = game.MoveCard(game.Hand[0].InstanceId, PlaytestZone.Battlefield);
        game = game.MoveCard(game.Hand[0].InstanceId, PlaytestZone.Battlefield);

        Assert.Equal([new PlaytestPoint(0, 0), new PlaytestPoint(PlaytestTable.SlotSize, 0)], game.Battlefield.Select(card => card.Position));
    }

    [Fact]
    public void ATokenMovedOnTheBattlefieldStaysAToken()
    {
        var game = KeptGame().CreateToken("Goblin", "1/1");

        var moved = game.PlaceOnBattlefield(game.Battlefield[0].InstanceId, new PlaytestPoint(600, 400));

        Assert.True(moved.Battlefield.Single().IsToken);
    }

    private static PlaytestState KeptGame() => PlaytestState.New(PlaytestCards.Distinct(60), [], seed: 3).StartGame().KeepHand([]);

    [Fact]
    public void PlacingACardFromAnotherZoneAtAPointPutsItThere()
    {
        var game = KeptGame();
        var id = game.Hand[0].InstanceId;

        var placed = game.PlaceOnBattlefield(id, new PlaytestPoint(300, 200));

        Assert.Equal(new PlaytestPoint(300, 200), placed.Battlefield.Single().Position);
        Assert.DoesNotContain(placed.Hand, card => card.InstanceId == id);
    }

    [Fact]
    public void APointOutsideTheTableIsKeptInsideIt()
    {
        var game = KeptGame();

        var placed = game.PlaceOnBattlefield(game.Hand[0].InstanceId, new PlaytestPoint(-50, 5000));

        Assert.Equal(new PlaytestPoint(0, PlaytestTable.Height - PlaytestTable.CardHeight), placed.Battlefield.Single().Position);
    }

    [Fact]
    public void ATappedCardIsKeptInsideTheTableByItsTurnedShape()
    {
        var game = KeptGame();
        game = game.MoveCard(game.Hand[0].InstanceId, PlaytestZone.Battlefield);
        game = game.Tap(game.Battlefield[0].InstanceId);

        var placed = game.PlaceOnBattlefield(game.Battlefield[0].InstanceId, new PlaytestPoint(PlaytestTable.Width, 0));

        Assert.Equal(PlaytestTable.Width - PlaytestTable.CardHeight, placed.Battlefield[0].Position!.Value.X);
    }

    [Fact]
    public void TappingACardAtTheEdgeKeepsItInsideTheTable()
    {
        var game = KeptGame();
        game = game.PlaceOnBattlefield(game.Hand[0].InstanceId, new PlaytestPoint(PlaytestTable.Width, 0));

        var tapped = game.Tap(game.Battlefield[0].InstanceId);

        Assert.Equal(PlaytestTable.Width - PlaytestTable.CardHeight, tapped.Battlefield[0].Position!.Value.X);
    }

    [Fact]
    public void PlacingABattlefieldCardMovesItAndBringsItToTheFront()
    {
        var game = KeptGame();
        game = game.MoveCard(game.Hand[0].InstanceId, PlaytestZone.Battlefield);
        game = game.MoveCard(game.Hand[0].InstanceId, PlaytestZone.Battlefield);
        var first = game.Battlefield[0];

        var moved = game.PlaceOnBattlefield(first.InstanceId, new PlaytestPoint(500, 300));

        Assert.Equal(first.InstanceId, moved.Battlefield[^1].InstanceId);
        Assert.Equal(new PlaytestPoint(500, 300), moved.Battlefield[^1].Position);
        Assert.Equal(2, moved.Battlefield.Count);
        Assert.EndsWith($"moved {first.Card.Name} on the battlefield", moved.Log[^1]);
        Assert.Same(game, moved.Undo());
    }

    [Fact]
    public void AFreeSlotIsOneNoCardCovers()
    {
        var game = KeptGame();
        game = game.PlaceOnBattlefield(game.Hand[0].InstanceId, new PlaytestPoint(100, 10));

        game = game.MoveCard(game.Hand[0].InstanceId, PlaytestZone.Battlefield);

        Assert.Equal(new PlaytestPoint(2 * PlaytestTable.SlotSize, 0), game.Battlefield[^1].Position);
    }

    [Fact]
    public void ATappedCardCoversTheSlotsOfItsTurnedShape()
    {
        var game = KeptGame();
        game = game.PlaceOnBattlefield(game.Hand[0].InstanceId, new PlaytestPoint(40, 0));
        game = game.Tap(game.Battlefield[0].InstanceId);

        game = game.MoveCard(game.Hand[0].InstanceId, PlaytestZone.Battlefield);

        Assert.Equal(new PlaytestPoint(2 * PlaytestTable.SlotSize, 0), game.Battlefield[^1].Position);
    }

    [Fact]
    public void LeavingTheBattlefieldForgetsThePosition()
    {
        var game = KeptGame();
        game = game.PlaceOnBattlefield(game.Hand[0].InstanceId, new PlaytestPoint(500, 300));
        var id = game.Battlefield[0].InstanceId;

        var buried = game.MoveCard(id, PlaytestZone.Graveyard);
        var back = buried.MoveCard(id, PlaytestZone.Battlefield);

        Assert.Null(buried.Graveyard[0].Position);
        Assert.Equal(new PlaytestPoint(0, 0), back.Battlefield.Single().Position);
    }

    [Fact]
    public void TokensTakeOneFreeSlotEach()
    {
        var game = KeptGame();

        var tokens = game.CreateToken("Goblin", "1/1", 3);

        Assert.Equal(
            [new PlaytestPoint(0, 0), new PlaytestPoint(PlaytestTable.SlotSize, 0), new PlaytestPoint(2 * PlaytestTable.SlotSize, 0)],
            tokens.Battlefield.Select(card => card.Position));
    }

    [Fact]
    public void TidyingUpPutsEveryPermanentInSlotOrder()
    {
        var game = KeptGame();
        game = game.PlaceOnBattlefield(game.Hand[0].InstanceId, new PlaytestPoint(700, 500));
        game = game.PlaceOnBattlefield(game.Hand[0].InstanceId, new PlaytestPoint(33, 400));

        var tidy = game.TidyUpBattlefield();

        Assert.Equal([new PlaytestPoint(0, 0), new PlaytestPoint(PlaytestTable.SlotSize, 0)], tidy.Battlefield.Select(card => card.Position));
        Assert.EndsWith("tidied up the battlefield", tidy.Log[^1]);
        Assert.Same(game, tidy.Undo());
    }

    // verification
    [Fact]
    public void ACardSearchedOntoTheBattlefieldTakesAFreeSlot()
    {
        var game = KeptGame();

        var found = game.TakeFromLibrary(game.Library[3].InstanceId, PlaytestZone.Battlefield);

        Assert.Equal(new PlaytestPoint(0, 0), found.Battlefield.Single().Position);
    }

    [Fact]
    public void WhenEverySlotIsTakenANewCardStillLandsInsideTheTable()
    {
        var game = PlaytestState.New(PlaytestCards.Distinct(100), [], seed: 5).StartGame().KeepHand([]);
        game = game.CreateToken("Treasure", null, PlaytestTable.Columns * PlaytestTable.Rows);

        game = game.MoveCard(game.Hand[0].InstanceId, PlaytestZone.Battlefield);

        var position = game.Battlefield[^1].Position!.Value;
        Assert.InRange(position.X, 0, PlaytestTable.Width - PlaytestTable.CardWidth);
        Assert.InRange(position.Y, 0, PlaytestTable.Height - PlaytestTable.CardHeight);
    }
}
