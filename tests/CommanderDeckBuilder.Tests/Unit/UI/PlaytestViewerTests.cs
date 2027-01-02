using System.IO;
using System.Windows;
using System.Windows.Controls;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The library menu with an amount, the card viewer (top N, scry, search, graveyard, exile) and the
/// statistics panel of the playtest table (#21 steps 8–9, slice 8b).
public sealed class PlaytestViewerTests
{
    // Suite: library menu and viewer
    [Fact]
    public async Task DrawAndMillUseTheChosenAmount()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        table.LibraryAmount = 3;

        table.DrawManyCommand.Execute(null);
        table.MillCommand.Execute(null);

        Assert.Equal((10, 3), (table.Hand.Count, table.Graveyard.Count));
    }

    [Fact]
    public async Task LookingAtTheTopShowsThoseCardsInOrderUntilClosed()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        table.LibraryAmount = 3;

        table.PeekCommand.Execute(null);

        Assert.True(table.IsViewerOpen);
        Assert.Equal(Ids(table.State.Library.Take(3)), Ids(table.Viewer.Select(card => card.Card)));
        table.CloseViewerCommand.Execute(null);
        Assert.False(table.IsViewerOpen);
    }

    [Fact]
    public async Task ScryingSendsTheMarkedCardsToTheBottom()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        table.LibraryAmount = 2;
        var (first, second) = (table.State.Library[0].InstanceId, table.State.Library[1].InstanceId);

        table.ScryCommand.Execute(null);
        table.ClickCommand.Execute(table.Viewer[0]);
        table.ConfirmScryCommand.Execute(null);

        Assert.Equal((second, first), (table.State.Library[0].InstanceId, table.State.Library[^1].InstanceId));
        Assert.False(table.IsViewerOpen);
    }

    [Fact]
    public async Task SearchingTakesTheChosenCardIntoTheHandAndShuffles()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        var libraryCount = table.LibraryCount;

        table.SearchCommand.Execute(null);
        Assert.True(table.IsSearching);
        Assert.Equal(table.State.SearchLibrary().Select(card => card.InstanceId), Ids(table.Viewer.Select(card => card.Card)));
        var chosen = table.Viewer[5];
        table.TakeToHandCommand.Execute(chosen);

        Assert.Equal(chosen.Card.InstanceId, table.Hand[^1].Card.InstanceId);
        Assert.Equal(libraryCount - 1, table.LibraryCount);
        Assert.False(table.IsViewerOpen);
        Assert.Contains("shuffled", table.Log[0]);
    }

    [Fact]
    public async Task TheGraveyardListFollowsTheGame()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        table.ToGraveyardCommand.Execute(table.Hand[0]);
        table.ToGraveyardCommand.Execute(table.Hand[0]);

        table.ShowGraveyardCommand.Execute(null);
        table.ToHandCommand.Execute(table.Viewer[0]);

        Assert.Equal(Ids(table.State.Graveyard), Ids(table.Viewer.Select(card => card.Card)));
        Assert.Single(table.Viewer);
    }

    [Fact]
    public async Task TheExileListShowsTheExiledCards()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        table.ToExileCommand.Execute(table.Hand[0]);

        table.ShowExileCommand.Execute(null);

        Assert.Equal(Ids(table.State.Exile), Ids(table.Viewer.Select(card => card.Card)));
    }

    // Suite: statistics panel
    [Fact]
    public async Task TheStatisticsShowAThousandSimulatedOpeningHands()
    {
        var table = await PlaytestTableTests.KeptTableAsync();

        table.ShowStatisticsCommand.Execute(null);

        Assert.Equal(1000, table.Statistics!.Hands);
        Assert.Equal(OpeningHandStatistics.Simulate(table.State.DeckCards, 1000, table.State.Seed).LandCounts, table.Statistics.LandCounts);
    }

    [Fact]
    public async Task TheOddsByTurnFollowTheChosenCardAndTurn()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        table.ShowStatisticsCommand.Execute(null);

        table.OddsCard = "Mountain 1";
        table.OddsTurn = 3;

        Assert.Contains("Mountain 1", table.OddsCards);
        Assert.Equal(Hypergeometric.AtLeastOneByTurn(40, 1, 3, onThePlay: true), table.Odds, 6);
    }

    // Suite: the view
    [Fact]
    public void TheTableOffersTheLibraryMenuTheListsAndTheStatistics()
    {
        var view = File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/PlaytestView.xaml"));

        foreach (var command in new[] { "DrawMany", "Mill", "Peek", "Scry", "ConfirmScry", "Search", "TakeToHand", "ShowGraveyard", "ShowExile", "CloseViewer", "ShowStatistics" })
        {
            Assert.Contains($"{command}Command", view);
        }
    }

    [Fact]
    public async Task TheViewerLeavesTheRightSideToTheHoveredCard()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        table.SearchCommand.Execute(null);

        Sta.Run(() =>
        {
            var view = new PlaytestView();
            view.DataContext = table;
            view.Measure(new Size(1280, 760));
            view.Arrange(new Rect(0, 0, 1280, 760));
            view.UpdateLayout();
            var panel = (FrameworkElement)view.FindName("ViewerPanel");
            var preview = (Image)view.FindName("ViewerPreview");

            Assert.Equal("HoveredImagePath", System.Windows.Data.BindingOperations.GetBinding(preview, Image.SourceProperty).Path.Path);
            var panelRight = panel.TranslatePoint(new Point(panel.ActualWidth, 0), view).X;
            Assert.InRange(panelRight, 800, 900); // the cards keep most of the width, the preview the rest
        });
    }

    [Fact]
    public async Task OpeningAListDuringTheMulliganKeepsTheCardsMarkedForTheBottom()
    {
        var table = await PlaytestTableTests.TableAsync();
        table.MulliganCommand.Execute(null);
        table.MulliganCommand.Execute(null); // the first one is free in Commander
        table.ClickCommand.Execute(table.Hand[1]);

        table.ShowGraveyardCommand.Execute(null);
        table.CloseViewerCommand.Execute(null);
        table.ScryCommand.Execute(null);

        Assert.False(table.IsScrying);
        Assert.True(table.Hand[1].IsMarkedForBottom);
        Assert.True(table.KeepCommand.CanExecute(null));
    }

    [Fact]
    public async Task ANewGameForgetsTheStatisticsAndTheViewerOfThePreviousOne()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        table.ShowStatisticsCommand.Execute(null);
        table.OddsCard = "Mountain 1";
        table.ShowGraveyardCommand.Execute(null);

        table.RestartCommand.Execute(null);

        Assert.Equal((null, null, false), (table.Statistics, table.OddsCard, table.IsViewerOpen));
    }

    [Fact]
    public async Task TheCardChoiceOfTheOddsSurvivesTheGameActions()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        var cards = table.OddsCards;

        table.DrawCommand.Execute(null);

        Assert.Same(cards, table.OddsCards);
    }

    private static int[] Ids(IEnumerable<PlaytestCard> cards) => cards.Select(card => card.InstanceId).ToArray();
}
