using System.IO;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Selecting battlefield cards with a rectangle and acting on all of them (#21 feedback, slice 13).
public sealed class PlaytestSelectionTests
{

    // Suite: the selection
    [Fact]
    public async Task DrawingARectangleSelectsTheCardsItTouches()
    {
        var table = await ThreePermanentsAsync();

        table.SelectArea(0, 0, PlaytestTable.SlotSize + 10, 50);

        Assert.Equal([true, true, false], table.Battlefield.Select(card => card.IsSelected));
    }

    // Suite: review of slice 13
    [Fact]
    public async Task AMixedSelectionLogsOnlyTheCardsThatChange()
    {
        var table = await ThreePermanentsAsync();
        table.TapCommand.Execute(table.Battlefield[0]);
        table.SelectArea(0, 0, 2000, 1000);

        table.TapCommand.Execute(table.Battlefield[1]);

        Assert.All(table.Battlefield, card => Assert.True(card.IsTapped));
        Assert.Equal(2, table.Log[0].Split("; ").Length);
    }

    [Fact]
    public async Task TurningASelectionFaceDownFollowsTheClickedCard()
    {
        var table = await ThreePermanentsAsync();
        table.ToggleFaceDownCommand.Execute(table.Battlefield[0]);
        table.SelectArea(0, 0, 2000, 1000);

        table.ToggleFaceDownCommand.Execute(table.Battlefield[1]);

        Assert.All(table.Battlefield, card => Assert.True(card.FaceDown));
    }

    [Fact]
    public void TheRectangleStartsOnlyOnTheEmptyTable()
    {
        var code = File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/PlaytestView.xaml.cs"));

        Assert.Contains("e.OriginalSource is not Canvas", code);
    }

    internal static async Task<PlaytestViewModel> ThreePermanentsAsync()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        for (var i = 0; i < 3; i++)
        {
            table.ToBattlefieldCommand.Execute(table.Hand[0]);
        }

        return table;
    }

    [Fact]
    public async Task AnActionOnASelectedCardActsOnTheWholeSelection()
    {
        var table = await ThreePermanentsAsync();
        table.SelectArea(0, 0, PlaytestTable.SlotSize + 10, 50);
        var lines = table.Log.Count;

        table.ToLibraryBottomCommand.Execute(table.Battlefield[0]);

        Assert.Single(table.Battlefield);
        Assert.Equal(lines + 1, table.Log.Count);
        Assert.Empty(table.Battlefield.Where(card => card.IsSelected));
    }

    [Fact]
    public async Task ClickingAnEmptySpotClearsTheSelection()
    {
        var table = await ThreePermanentsAsync();
        table.SelectArea(0, 0, 2000, 1000);

        table.ClearSelection();

        Assert.DoesNotContain(table.Battlefield, card => card.IsSelected);
    }

    // verification
    [Fact]
    public async Task AnActionOnAnUnselectedCardActsOnItAlone()
    {
        var table = await ThreePermanentsAsync();
        table.SelectArea(0, 0, 50, 50);

        table.TapCommand.Execute(table.Battlefield[2]);

        Assert.Equal([false, false, true], table.Battlefield.Select(card => card.IsTapped));
    }

    [Fact]
    public async Task TappingASelectedCardTapsTheSelection()
    {
        var table = await ThreePermanentsAsync();
        table.SelectArea(0, 0, 2000, 1000);

        table.ClickCommand.Execute(table.Battlefield[1]);

        Assert.All(table.Battlefield, card => Assert.True(card.IsTapped));
        Assert.All(table.Battlefield, card => Assert.True(card.IsSelected));
    }

    // Suite: the view
    [Fact]
    public void TheBattlefieldDrawsTheSelectionRectangle()
    {
        var view = File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/PlaytestView.xaml"));

        Assert.Contains("x:Name=\"SelectionBox\"", view);
        Assert.Contains("MouseLeftButtonDown=\"Battlefield_MouseLeftButtonDown\"", view);
        Assert.Contains("{Binding IsSelected,", view);
    }
}
