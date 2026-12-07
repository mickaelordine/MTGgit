using System.Xml.Linq;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Dragging a card near the top or bottom of the card area scrolls it; the middle stays still (round 6, R2).
public sealed class DragAutoScrollTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Theory]
    [InlineData(150)]
    [InlineData(300)]
    [InlineData(450)]
    public void TheMiddleOfTheCardAreaDoesNotScroll(double y)
    {
        Assert.Equal(0, DragAutoScroll.StepFor(y, 600));
    }

    [Fact]
    public void TheUpperPartScrollsUpFasterNearTheEdge()
    {
        var nearEdge = DragAutoScroll.StepFor(5, 600);
        var inBand = DragAutoScroll.StepFor(100, 600);

        Assert.True(inBand < 0);
        Assert.True(nearEdge < inBand);
        Assert.Equal(-DragAutoScroll.MaxStep, DragAutoScroll.StepFor(-20, 600));
    }

    [Fact]
    public void TheLowerPartScrollsDownFasterNearTheEdge()
    {
        var nearEdge = DragAutoScroll.StepFor(595, 600);
        var inBand = DragAutoScroll.StepFor(500, 600);

        Assert.True(inBand > 0);
        Assert.True(nearEdge > inBand);
        Assert.Equal(DragAutoScroll.MaxStep, DragAutoScroll.StepFor(640, 600));
    }

    [Fact]
    public void AnEmptyAreaNeverScrolls()
    {
        Assert.Equal(0, DragAutoScroll.StepFor(0, 0));
    }

    [Fact]
    public void TheCardAreaScrollsWhileACardIsDraggedOverIt()
    {
        var scroller = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"))
            .Descendants(Presentation + "ScrollViewer")
            .Single(viewer => viewer.Descendants(Presentation + "ItemsControl").Any(items => (string?)items.Attribute("ItemsSource") == "{Binding Groups}"));

        Assert.Equal(("True", "CardArea_PreviewDragOver"), ((string?)scroller.Attribute("AllowDrop"), (string?)scroller.Attribute("PreviewDragOver")));
    }
}
