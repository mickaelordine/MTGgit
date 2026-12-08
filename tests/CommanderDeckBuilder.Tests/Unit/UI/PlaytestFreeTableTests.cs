using System.IO;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The battlefield as a free table: cards at (x, y), drop at a point, tidy up (#21 follow-up, slice 9).
public sealed class PlaytestFreeTableTests
{
    // Suite: the table view model
    [Fact]
    public async Task BattlefieldCardsShowTheirPosition()
    {
        var table = await PlaytestTableTests.KeptTableAsync();

        table.ToBattlefieldCommand.Execute(table.Hand[0]);
        table.ToBattlefieldCommand.Execute(table.Hand[0]);

        Assert.Equal([(0.0, 0.0), (PlaytestTable.SlotSize, 0.0)], table.Battlefield.Select(card => (card.X, card.Y)));
    }

    [Fact]
    public async Task DroppingOnTheBattlefieldAtAPointPlacesTheCardThere()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        var id = table.Hand[0].Card.InstanceId;

        table.DropOnBattlefield(id, 300, 200);
        table.DropOnBattlefield(id, 420, 80);

        var card = table.Battlefield.Single();
        Assert.Equal((id, 420.0, 80.0), (card.Card.InstanceId, card.X, card.Y));
    }

    [Fact]
    public async Task TidyUpArrangesTheBattlefield()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        table.DropOnBattlefield(table.Hand[0].Card.InstanceId, 700, 500);

        table.TidyUpCommand.Execute(null);

        Assert.Equal((0.0, 0.0), (table.Battlefield[0].X, table.Battlefield[0].Y));
    }

    // Suite: the view
    [Fact]
    public async Task TheTableHasTheSizeOfTheCoreTable()
    {
        var table = await PlaytestTableTests.KeptTableAsync();

        Assert.Equal((PlaytestTable.Width, PlaytestTable.Height), (table.TableWidth, table.TableHeight));
    }

    [Fact]
    public void TheBattlefieldIsAFreeCanvasWithTidyUp()
    {
        var view = File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/PlaytestView.xaml"));

        Assert.Contains("<Canvas Width=\"{Binding TableWidth}\" Height=\"{Binding TableHeight}\"", view);
        Assert.Contains("Property=\"Canvas.Left\" Value=\"{Binding X}\"", view);
        Assert.Contains("Property=\"Canvas.Top\" Value=\"{Binding Y}\"", view);
        Assert.Contains("{Binding TidyUpCommand}", view);
    }
}
