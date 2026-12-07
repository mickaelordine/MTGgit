using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Deck groups fill as many columns as fit the width; each group goes to the shortest column; only the height grows (round 4, R6).
public sealed class ColumnFlowTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Theory]
    [InlineData(600, 2)]
    [InlineData(840, 3)]
    [InlineData(200, 1)]
    [InlineData(double.PositiveInfinity, 1)]
    [InlineData(double.NaN, 1)]
    [InlineData(0, 1)]
    public void AsManyColumnsAsFitTheWidth(double width, int columns)
    {
        Assert.Equal(columns, ColumnFlow.ColumnsFor(width, 280));
    }

    [Fact]
    public void EachGroupGoesToTheShortestColumnLeftmostFirst()
    {
        Assert.Equal([new ColumnSlot(0, 0), new ColumnSlot(1, 0), new ColumnSlot(0, 100)], ColumnFlow.Place([100, 150, 50], 2));
    }

    [Fact]
    public void ATallGroupLetsTheOthersFillTheOtherColumns()
    {
        Assert.Equal([new ColumnSlot(0, 0), new ColumnSlot(1, 0), new ColumnSlot(1, 100), new ColumnSlot(1, 200)], ColumnFlow.Place([500, 100, 100, 100], 2));
    }

    [Fact]
    public void OneColumnStacksEveryGroup()
    {
        Assert.Equal([new ColumnSlot(0, 0), new ColumnSlot(0, 500)], ColumnFlow.Place([500, 500], 1));
    }

    [Fact]
    public void ThePanelSharesTheWidthAndGrowsOnlyDownwards()
    {
        Sta.Run(() =>
        {
            var panel = new ColumnFlowPanel { MinColumnWidth = 280 };
            foreach (var _ in Enumerable.Range(0, 3))
            {
                panel.Children.Add(new Border { Height = 200 });
            }

            panel.Measure(new Size(600, double.PositiveInfinity));
            panel.Arrange(new Rect(new Size(600, panel.DesiredSize.Height)));

            Assert.Equal(new Size(600, 400), panel.DesiredSize);
            Assert.Equal(new Point(300, 0), panel.Children[1].TranslatePoint(new Point(), panel));
            Assert.Equal(new Point(0, 200), panel.Children[2].TranslatePoint(new Point(), panel));
            Assert.Equal(300, ((Border)panel.Children[0]).ActualWidth);
        });
    }

    [Fact]
    public void TheDeckGroupsScrollVerticallyOnly()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));

        var groups = view.Descendants(Presentation + "ItemsControl").Single(items => (string?)items.Attribute("ItemsSource") == "{Binding Groups}");
        var panel = Assert.Single(groups.Descendants(), element => element.Name.LocalName == "ColumnFlowPanel");
        Assert.Equal("280", (string?)panel.Attribute("MinColumnWidth"));
        var scroll = groups.Ancestors(Presentation + "ScrollViewer").First();
        Assert.Equal("Disabled", (string?)scroll.Attribute("HorizontalScrollBarVisibility"));
    }

    [Fact]
    public void APinnedGroupClosesTheLastColumnAndTheOthersMakeRoomForIt()
    {
        // Lands (300) are last; the others are balanced as if the lands already sat in the last column.
        var slots = ColumnFlow.Place([250, 100, 100, 300], 2, pinned: [false, false, false, true]);

        Assert.Equal([new ColumnSlot(0, 0), new ColumnSlot(0, 250), new ColumnSlot(1, 0), new ColumnSlot(1, 100)], slots);
    }

    [Fact]
    public void WithOneColumnThePinnedGroupIsAtTheBottom()
    {
        var slots = ColumnFlow.Place([300, 100, 50], 1, pinned: [true, false, false]);

        Assert.Equal([new ColumnSlot(0, 150), new ColumnSlot(0, 0), new ColumnSlot(0, 100)], slots);
    }

    [Fact]
    public void ThePanelPinsTheChildrenMarkedToTheEnd()
    {
        Sta.Run(() =>
        {
            var panel = new ColumnFlowPanel { MinColumnWidth = 280 };
            var lands = new Border { Height = 300 };
            ColumnFlowPanel.SetPinToEnd(lands, true);
            panel.Children.Add(lands);
            panel.Children.Add(new Border { Height = 100 });

            panel.Measure(new Size(600, double.PositiveInfinity));
            panel.Arrange(new Rect(new Size(600, panel.DesiredSize.Height)));

            Assert.Equal(new Point(0, 0), panel.Children[1].TranslatePoint(new Point(), panel));
            Assert.Equal(new Point(300, 0), lands.TranslatePoint(new Point(), panel));
        });
    }

    [Fact]
    public void TheLandGroupIsPinnedToTheEndOfTheView()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));

        var groups = view.Descendants(Presentation + "ItemsControl").Single(items => (string?)items.Attribute("ItemsSource") == "{Binding Groups}");
        Assert.Contains(groups.Descendants(Presentation + "Setter"), setter =>
            (string?)setter.Attribute("Property") == "local:ColumnFlowPanel.PinToEnd" && (string?)setter.Attribute("Value") == "{Binding IsLand}");
    }
}
