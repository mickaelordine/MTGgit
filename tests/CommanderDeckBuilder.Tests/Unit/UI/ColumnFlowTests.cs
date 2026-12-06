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
}
