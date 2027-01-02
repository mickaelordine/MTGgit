using CommanderDeckBuilder.Core;
using System.IO;
using System.Windows.Input;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The playtest table: opening it from the deck page, the mulligan screen, the top bar and card actions (#21 steps 9–10).
public sealed class PlaytestTableTests
{
    // Suite: opening the table and the mulligan screen
    [Fact]
    public async Task ThePlaytestButtonOpensTheTableWithTheOpeningHandOfTheOpenDeck()
    {
        var (harness, shell) = await ShellWithDeckAsync();

        shell.Builder.PlaytestCommand.Execute(null);

        var table = Assert.IsType<PlaytestViewModel>(shell.CurrentPage);
        Assert.Equal(7, table.Hand.Count);
        Assert.Equal(["Krenko, Mob Boss"], table.Command.Select(card => card.Name));
        Assert.Equal((40, true), (table.Life, table.IsChoosingHand));
        Assert.Equal(harness.Seeds.Given[0], table.State.Seed);
    }

    [Fact]
    public async Task BackReturnsToTheDeckPage()
    {
        var (_, shell) = await ShellWithDeckAsync();
        shell.Builder.PlaytestCommand.Execute(null);

        ((PlaytestViewModel)shell.CurrentPage!).BackCommand.Execute(null);

        Assert.Same(shell.Builder, shell.CurrentPage);
    }

    [Fact]
    public async Task AfterAMulliganTheChosenCardsGoToTheBottomWhenTheHandIsKept()
    {
        var table = await TableAsync();
        table.MulliganCommand.Execute(null);
        table.MulliganCommand.Execute(null); // the first one is free in Commander
        Assert.Equal("Opening hand · mulligans: 2 (the first is free) · click 1 card to put on the bottom", table.OpeningHandText);
        Assert.False(table.KeepCommand.CanExecute(null));

        var chosen = table.Hand[3];
        table.ToggleBottomCommand.Execute(chosen);

        Assert.Equal(chosen.Card.InstanceId, table.Hand.Single(card => card.IsMarkedForBottom).Card.InstanceId);
        Assert.True(table.KeepCommand.CanExecute(null));
        table.KeepCommand.Execute(null);
        Assert.Equal((6, false, 1), (table.Hand.Count, table.IsChoosingHand, table.Turn));
        Assert.Equal(chosen.Card.InstanceId, table.State.Library[^1].InstanceId);
    }

    // verification
    [Fact]
    public async Task EveryCardShowsTheImageOfItsPrinting()
    {
        var table = await TableAsync();

        await table.ImagesLoaded;

        Assert.All(table.Hand, card => Assert.Equal(FakeImageCacheService.PathFor(Guid.Parse(card.Card.Card.PrintingId)), card.ImagePath));
    }

    // Suite: top bar
    [Fact]
    public async Task TheTopBarButtonsPlayTheGame()
    {
        var table = await KeptTableAsync();

        table.DrawCommand.Execute(null);
        Assert.Equal(8, table.Hand.Count);
        table.NextTurnCommand.Execute(null);
        Assert.Equal((2, 9), (table.Turn, table.Hand.Count));
        table.LoseLifeCommand.Execute(null);
        table.LoseLifeCommand.Execute(null);
        table.GainLifeCommand.Execute(null);
        Assert.Equal(39, table.Life);
        table.UndoCommand.Execute(null);
        Assert.Equal(38, table.Life);
    }

    [Fact]
    public async Task ShufflingAndUntappingAllGoThroughTheGame()
    {
        var table = await KeptTableAsync();
        var permanent = table.Hand[0];
        table.ToBattlefieldCommand.Execute(permanent);
        table.TapCommand.Execute(table.Battlefield[0]);
        var library = table.State.Library;

        table.UntapAllCommand.Execute(null);
        table.ShuffleCommand.Execute(null);

        Assert.False(table.Battlefield[0].IsTapped);
        Assert.NotEqual(library.Select(card => card.InstanceId), table.State.Library.Select(card => card.InstanceId));
    }

    [Fact]
    public async Task RestartDealsANewGameWithANewSeed()
    {
        var (harness, table) = await HarnessTableAsync();
        table.KeepCommand.Execute(null);
        table.NextTurnCommand.Execute(null);

        table.RestartCommand.Execute(null);

        Assert.Equal((0, 7, true), (table.Turn, table.Hand.Count, table.IsChoosingHand));
        Assert.Equal(harness.Seeds.Given[1], table.State.Seed);
    }

    [Fact]
    public async Task TheLogShowsTheActionsNewestFirst()
    {
        var table = await KeptTableAsync();

        table.DrawCommand.Execute(null);

        Assert.StartsWith("Turn 1: drew ", table.Log[0]);
        Assert.Equal(table.State.Log.Count, table.Log.Count);
    }

    // verification
    [Fact]
    public async Task TheLibraryShowsOnlyItsCardCount()
    {
        var table = await KeptTableAsync();

        Assert.Equal(table.State.Library.Count, table.LibraryCount);
    }

    // Suite: card actions
    [Fact]
    public async Task ClickingABattlefieldCardTapsAndUntapsIt()
    {
        var table = await KeptTableAsync();
        table.ToBattlefieldCommand.Execute(table.Hand[0]);

        table.ClickCommand.Execute(table.Battlefield[0]);
        Assert.True(table.Battlefield[0].IsTapped);
        table.ClickCommand.Execute(table.Battlefield[0]);
        Assert.False(table.Battlefield[0].IsTapped);
    }

    [Fact]
    public async Task AfterTheFreeMulliganTheSevenCardsCanBeKeptAtOnce()
    {
        var table = await TableAsync();
        Assert.Equal("Opening hand", table.OpeningHandText);
        table.MulliganCommand.Execute(null);

        table.ClickCommand.Execute(table.Hand[0]); // nothing to put on the bottom: not marked

        Assert.False(table.Hand[0].IsMarkedForBottom);
        Assert.Equal("Opening hand · mulligans: 1 (the first is free)", table.OpeningHandText);
        Assert.True(table.KeepCommand.CanExecute(null));
        table.KeepCommand.Execute(null);
        Assert.Equal((7, 1), (table.Hand.Count, table.Turn));
    }

    [Fact]
    public async Task DuringTheMulliganAClickMarksOnlyHandCardsForTheBottom()
    {
        var table = await TableAsync();
        table.MulliganCommand.Execute(null);
        table.MulliganCommand.Execute(null); // the first one is free in Commander

        table.ClickCommand.Execute(table.Command[0]);
        Assert.False(table.KeepCommand.CanExecute(null));
        table.ClickCommand.Execute(table.Hand[2]);

        Assert.True(table.Hand[2].IsMarkedForBottom);
        Assert.True(table.KeepCommand.CanExecute(null));
    }

    [Fact]
    public async Task TheContextMenuMovesACardToEveryZone()
    {
        var table = await KeptTableAsync();
        var card = table.Hand[0];
        var id = card.Card.InstanceId;

        table.ToGraveyardCommand.Execute(card);
        Assert.Equal(id, table.Graveyard[0].Card.InstanceId);
        table.ToExileCommand.Execute(table.Graveyard[0]);
        Assert.Equal(id, table.Exile[0].Card.InstanceId);
        table.ToLibraryBottomCommand.Execute(table.Exile[0]);
        Assert.Equal(id, table.State.Library[^1].InstanceId);
        table.ToHandCommand.Execute(new PlaytestCardView(table.State.Library[^1], null));
        Assert.Equal(id, table.Hand[^1].Card.InstanceId);
        table.ToLibraryTopCommand.Execute(table.Hand[^1]);
        Assert.Equal(id, table.State.Library[0].InstanceId);
    }

    [Fact]
    public async Task FaceDownComesFromTheContextMenu()
    {
        var table = await KeptTableAsync();
        table.ToBattlefieldCommand.Execute(table.Hand[0]);

        table.ToggleFaceDownCommand.Execute(table.Battlefield[0]);

        Assert.True(table.Battlefield[0].FaceDown);
    }

    [Fact]
    public async Task DroppingACardOnAZoneMovesItThere()
    {
        var table = await KeptTableAsync();
        var id = table.Hand[0].Card.InstanceId;

        table.Drop(id, PlaytestZone.Battlefield);

        Assert.Equal(id, table.Battlefield.Single().Card.InstanceId);
    }

    [Fact]
    public async Task TheCommanderCanBeCastFromTheCommandZoneAndReturn()
    {
        var table = await KeptTableAsync();

        table.ToBattlefieldCommand.Execute(table.Command[0]);
        Assert.Empty(table.Command);
        table.ToCommandZoneCommand.Execute(table.Battlefield.Single());

        Assert.Equal(["Krenko, Mob Boss"], table.Command.Select(card => card.Name));
    }

    // verification
    [Fact]
    public async Task HoveringACardShowsItEnlarged()
    {
        var table = await KeptTableAsync();
        await table.ImagesLoaded;

        table.HoverCommand.Execute(table.Hand[2]);

        Assert.Equal(table.Hand[2].ImagePath, table.HoveredImagePath);
    }

    // Suite: the view
    [Fact]
    public async Task TheKeyboardShortcutsOfTheIssueRunTheirCommands()
    {
        var table = await KeptTableAsync();

        Assert.Same(table.DrawCommand, table.CommandForKey(Key.D, ModifierKeys.None));
        Assert.Same(table.NextTurnCommand, table.CommandForKey(Key.N, ModifierKeys.None));
        Assert.Same(table.UntapAllCommand, table.CommandForKey(Key.U, ModifierKeys.None));
        Assert.Same(table.ShuffleCommand, table.CommandForKey(Key.S, ModifierKeys.None));
        Assert.Same(table.UndoCommand, table.CommandForKey(Key.Z, ModifierKeys.Control));
        Assert.Null(table.CommandForKey(Key.Z, ModifierKeys.None));
    }

    [Fact]
    public void TheDeckPageHasAPlaytestButton()
    {
        var builder = File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));

        Assert.Contains("Command=\"{Binding PlaytestCommand}\"", builder);
    }

    [Fact]
    public void TheShellShowsThePlaytestPageAndTheViewLoads()
    {
        Sta.Run(() =>
        {
            var shellXaml = File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/MainWindow.xaml"));
            Assert.Contains("<local:PlaytestView />", shellXaml);
            _ = new PlaytestView();
        });
    }

    internal static async Task<(UiHarness Harness, ShellViewModel Shell)> ShellWithDeckAsync()
    {
        var harness = new UiHarness();
        var shell = harness.CreateShell();
        harness.Printings.Add(Cards.Krenko, "DDT", "52", new DateOnly(2016, 11, 11));
        await harness.Session.CreateDeckAsync("Goblins", Cards.Krenko, null);
        foreach (var number in Enumerable.Range(1, 20))
        {
            DeckZonesViewModelTests.Add(harness, Cards.Card($"Goblin {number}", "R", "Creature — Goblin"));
        }

        foreach (var number in Enumerable.Range(1, 20))
        {
            DeckZonesViewModelTests.Add(harness, Cards.Card($"Mountain {number}", "", "Basic Land — Mountain"));
        }

        return (harness, shell);
    }

    internal static async Task<(UiHarness Harness, PlaytestViewModel Table)> HarnessTableAsync()
    {
        var (harness, shell) = await ShellWithDeckAsync();
        shell.Builder.PlaytestCommand.Execute(null);
        return (harness, (PlaytestViewModel)shell.CurrentPage!);
    }

    internal static async Task<PlaytestViewModel> TableAsync() => (await HarnessTableAsync()).Table;

    internal static async Task<PlaytestViewModel> KeptTableAsync()
    {
        var table = await TableAsync();
        table.KeepCommand.Execute(null);
        return table;
    }
}
