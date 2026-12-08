using System.IO;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Counters on the table's cards: +1/+1 as a total bottom-right, a plain counter as a number bottom-left, changed by
/// clicking their badges (#21 feedback, slices 11, 15 and 20).
public sealed class PlaytestCountersTests
{
    // Suite: counters on a card
    [Fact]
    public async Task PlusOneCountersShowAsTheirTotal()
    {
        var table = await PermanentTableAsync();

        table.AddPlusOneCounterCommand.Execute(table.Battlefield[0]);
        table.AddPlusOneCounterCommand.Execute(table.Battlefield[0]);

        Assert.Equal("+2/+2", table.Battlefield[0].PlusOne!.Text);
        Assert.Null(table.Battlefield[0].Counter);
    }

    [Fact]
    public async Task APlainCounterShowsAsABareNumber()
    {
        var table = await PermanentTableAsync();

        table.AddCounterCommand.Execute(table.Battlefield[0]);
        table.AddCounterCommand.Execute(table.Battlefield[0]);

        Assert.Equal("2", table.Battlefield[0].Counter!.Text);
        Assert.Null(table.Battlefield[0].PlusOne);
    }

    [Fact]
    public async Task ClickingABadgeChangesItsCount()
    {
        var table = await PermanentTableAsync();
        table.AddCounterCommand.Execute(table.Battlefield[0]);
        table.AddPlusOneCounterCommand.Execute(table.Battlefield[0]);

        table.IncreaseCounterCommand.Execute(table.Battlefield[0].Counter);
        table.DecreaseCounterCommand.Execute(table.Battlefield[0].PlusOne);

        Assert.Equal("2", table.Battlefield[0].Counter!.Text);
        Assert.Null(table.Battlefield[0].PlusOne);
    }

    [Fact]
    public async Task OneBadgeClickIsOneStepOfTheGame()
    {
        var table = await PermanentTableAsync();
        table.AddCounterCommand.Execute(table.Battlefield[0]);
        var lines = table.Log.Count;

        table.IncreaseCounterCommand.Execute(table.Battlefield[0].Counter);
        table.UndoCommand.Execute(null);

        Assert.Equal("1", table.Battlefield[0].Counter!.Text);
        Assert.Equal(lines, table.Log.Count);
    }

    [Fact]
    public async Task OnlyBattlefieldCardsGetCounters()
    {
        var table = await PermanentTableAsync();

        Assert.False(table.Hand[0].CanHaveCounters);
        Assert.True(table.Battlefield[0].CanHaveCounters);
    }

    // verification
    [Fact]
    public async Task BothMenuItemsCountForTheWholeSelection()
    {
        var table = await PlaytestSelectionTests.ThreePermanentsAsync();
        table.SelectArea(0, 0, PlaytestTable.Width, PlaytestTable.Height);

        table.AddPlusOneCounterCommand.Execute(table.Battlefield[0]);
        table.AddCounterCommand.Execute(table.Battlefield[1]);

        Assert.All(table.Battlefield, card => Assert.Equal("+1/+1", card.PlusOne!.Text));
        Assert.All(table.Battlefield, card => Assert.Equal("1", card.Counter!.Text));
    }

    // Suite: the view
    [Fact]
    public void TheCardMenuHasBothCounterItemsAndNoCounterTypes()
    {
        var view = File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/PlaytestView.xaml"));

        Assert.Contains("{Binding AddPlusOneCounterCommand}", view);
        Assert.Contains("{Binding AddCounterCommand}", view);
    }

    [Fact]
    public void LeftClickAddsOneAndRightClickRemovesOne()
    {
        var code = File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/PlaytestView.xaml.cs"));
        string Body(string handler)
        {
            var start = code.IndexOf($"void {handler}(", StringComparison.Ordinal);
            return code[start..code.IndexOf("\n    }", start, StringComparison.Ordinal)];
        }

        Assert.Contains("IncreaseCounterCommand", Body("Counter_MouseLeftButtonUp"));
        Assert.Contains("DecreaseCounterCommand", Body("Counter_MouseRightButtonUp"));
    }

    [Fact]
    public void TheCardShowsBothBadgesAndTheirClicks()
    {
        var view = File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/PlaytestView.xaml"));

        Assert.Contains("DataContext=\"{Binding PlusOne}\"", view);
        Assert.Contains("DataContext=\"{Binding Counter}\"", view);
        Assert.Contains("Event=\"MouseRightButtonUp\" Handler=\"Counter_MouseRightButtonUp\"", view);
        Assert.Contains("Event=\"MouseLeftButtonUp\" Handler=\"Counter_MouseLeftButtonUp\"", view);
        Assert.Contains("Event=\"MouseLeftButtonDown\" Handler=\"Counter_MouseLeftButtonDown\"", view);
    }

    [Fact]
    public void TheBadgesAreDrawnOutsideTheTurnedCard()
    {
        var view = File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/PlaytestView.xaml"));
        var template = view[view.IndexOf("x:Key=\"TableCardTemplate\"", StringComparison.Ordinal)..];
        var cardEnd = template.IndexOf("</Border.ContextMenu>", StringComparison.Ordinal);

        Assert.True(template.IndexOf("DataContext=\"{Binding Counter}\"", StringComparison.Ordinal) > template.IndexOf("</Border>", cardEnd, StringComparison.Ordinal));
    }

    [Fact]
    public void ThemedMenuItemsOpenTheirSubmenu()
    {
        var controls = File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/Themes/Controls.xaml"));
        var menuItem = controls[controls.IndexOf("<Style TargetType=\"MenuItem\">", StringComparison.Ordinal)..];
        menuItem = menuItem[..menuItem.IndexOf("</Style>", StringComparison.Ordinal)];

        Assert.Contains("IsOpen=\"{TemplateBinding IsSubmenuOpen}\"", menuItem);
        Assert.Contains("<ItemsPresenter", menuItem);
    }

    private static async Task<PlaytestViewModel> PermanentTableAsync()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        table.ToBattlefieldCommand.Execute(table.Hand[0]);
        return table;
    }
}
