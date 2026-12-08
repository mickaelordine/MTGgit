using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The rectangle selection moves as a group, keeping its distances (#21 feedback round 3, slice 21).
public sealed class PlaytestGroupMoveTests
{
    // Suite: moving the selection
    [Fact]
    public async Task DraggingASelectedCardMovesTheWholeSelectionKeepingItsDistances()
    {
        var table = await SelectedPermanentsAsync();
        var before = table.Battlefield.ToDictionary(card => card.Card.InstanceId, card => (card.X, card.Y));
        var dragged = table.Battlefield[0];

        table.DropOnBattlefield(dragged.Card.InstanceId, dragged.X + 100, dragged.Y + 200);

        Assert.All(table.Battlefield, card => Assert.Equal((before[card.Card.InstanceId].X + 100, before[card.Card.InstanceId].Y + 200), (card.X, card.Y)));
    }

    [Fact]
    public async Task AGroupMoveIsOneStepOfTheGame()
    {
        var table = await SelectedPermanentsAsync();
        var before = table.Battlefield.Select(card => (card.X, card.Y)).ToArray();
        var lines = table.Log.Count;
        var dragged = table.Battlefield[0];

        table.DropOnBattlefield(dragged.Card.InstanceId, dragged.X + 100, dragged.Y + 200);
        var linesAfterMove = table.Log.Count;
        table.UndoCommand.Execute(null);

        Assert.Equal(lines + 1, linesAfterMove);
        Assert.Equal(before, table.Battlefield.Select(card => (card.X, card.Y)));
    }

    [Fact]
    public async Task DroppingASelectedCardOnAZoneMovesTheWholeSelection()
    {
        var table = await SelectedPermanentsAsync();

        table.Drop(table.Battlefield[1].Card.InstanceId, PlaytestZone.Graveyard);

        Assert.Empty(table.Battlefield);
        Assert.Equal(3, table.Graveyard.Count);
    }

    // verification
    [Fact]
    public async Task AnUnselectedCardMovesAlone()
    {
        var table = await PlaytestSelectionTests.ThreePermanentsAsync();
        var first = table.Battlefield[0];
        table.SelectArea(PlaytestTable.SlotSize + 10, 0, PlaytestTable.Width, 50);
        var others = table.Battlefield.Skip(1).Select(card => (card.X, card.Y)).ToArray();

        table.DropOnBattlefield(first.Card.InstanceId, first.X + 30, first.Y + 300);

        Assert.Equal(others, table.Battlefield.Where(card => card.Card.InstanceId != first.Card.InstanceId).Select(card => (card.X, card.Y)));
    }

    private static async Task<PlaytestViewModel> SelectedPermanentsAsync()
    {
        var table = await PlaytestSelectionTests.ThreePermanentsAsync();
        table.SelectArea(0, 0, PlaytestTable.Width, PlaytestTable.Height);
        return table;
    }
}
