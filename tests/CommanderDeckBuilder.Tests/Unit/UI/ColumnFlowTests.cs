using System.Windows;
using System.Windows.Controls;
using System.Xml.Linq;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Deck groups flow top to bottom, then into a new column to the right; a group is never split.
public sealed class ColumnFlowTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public void GroupsStackInAColumnWhileTheyFit()
    {
        Assert.Equal([new ColumnSlot(0, 0), new ColumnSlot(0, 100), new ColumnSlot(0, 250)], ColumnFlow.Place([100, 150, 50], 300));
    }

    [Fact]
    public void AGroupThatDoesNotFitTheRestOfTheColumnStartsTheNextColumn()
    {
        Assert.Equal([new ColumnSlot(0, 0), new ColumnSlot(1, 0), new ColumnSlot(1, 150)], ColumnFlow.Place([200, 150, 100], 300));
    }

    [Fact]
    public void AGroupTallerThanAColumnGetsAColumnOfItsOwn()
    {
        Assert.Equal([new ColumnSlot(0, 0), new ColumnSlot(1, 0), new ColumnSlot(2, 0)], ColumnFlow.Place([100, 500, 50], 300));
    }

    [Theory]
    [InlineData(double.PositiveInfinity)]
    [InlineData(0)]
    [InlineData(double.NaN)]
    public void WithoutAKnownHeightEveryGroupStaysInOneColumn(double columnHeight)
    {
        Assert.Equal([new ColumnSlot(0, 0), new ColumnSlot(0, 500)], ColumnFlow.Place([500, 500], columnHeight));
    }

    [Fact]
    public void ThePanelGrowsOneColumnWidthPerColumn()
    {
        Sta.Run(() =>
        {
            var panel = new ColumnFlowPanel { ColumnWidth = 280, ColumnHeight = 450 };
            foreach (var _ in Enumerable.Range(0, 3))
            {
                panel.Children.Add(new Border { Height = 200 });
            }

            panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            panel.Arrange(new Rect(panel.DesiredSize));

            Assert.Equal(new Size(560, 400), panel.DesiredSize);
            Assert.Equal(new Point(280, 0), panel.Children[2].TranslatePoint(new Point(), panel));
        });
    }

    [Fact]
    public void TheDeckGroupsUseTheColumnFlowSizedToTheVisibleHeight()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));

        var groups = view.Descendants(Presentation + "ItemsControl").Single(items => (string?)items.Attribute("ItemsSource") == "{Binding Groups}");
        var panel = Assert.Single(groups.Descendants(), element => element.Name.LocalName == "ColumnFlowPanel");
        Assert.Equal("{Binding ViewportHeight, RelativeSource={RelativeSource AncestorType=ScrollViewer}}", (string?)panel.Attribute("ColumnHeight"));
        var scroll = groups.Ancestors(Presentation + "ScrollViewer").First();
        Assert.Equal("Auto", (string?)scroll.Attribute("HorizontalScrollBarVisibility"));
    }
}
