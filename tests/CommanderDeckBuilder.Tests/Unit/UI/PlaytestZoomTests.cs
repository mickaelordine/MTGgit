using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The battlefield fits its space without scroll bars and zooms with Ctrl+wheel (#21 feedback round 2, slice 17).
public sealed class PlaytestZoomTests
{
    private const double Notch = 120;

    // Suite: zoom math
    [Fact]
    public void ZoomingInKeepsThePointUnderTheMouse()
    {
        var zoom = PlaytestZoom.Fit.ZoomAt(400, 300, Notch);

        Assert.True(zoom.Scale > 1);
        Assert.Equal(400, 400 * zoom.Scale + zoom.OffsetX, 6);
        Assert.Equal(300, 300 * zoom.Scale + zoom.OffsetY, 6);
    }

    [Fact]
    public void ZoomingOutStopsAtTheWholeTable()
    {
        var zoom = PlaytestZoom.Fit.ZoomAt(400, 300, Notch).ZoomAt(400, 300, -Notch * 5);

        Assert.Equal(PlaytestZoom.Fit, zoom);
    }

    [Fact]
    public void ZoomingOutNeverShowsBeyondTheTable()
    {
        var zoom = PlaytestZoom.Fit.ZoomAt(PlaytestTable.Width / 2, PlaytestTable.Height / 2, Notch * 4).ZoomAt(0, 0, -Notch);

        Assert.InRange(zoom.OffsetX, PlaytestTable.Width * (1 - zoom.Scale), 0);
        Assert.InRange(zoom.OffsetY, PlaytestTable.Height * (1 - zoom.Scale), 0);
    }

    // verification
    [Fact]
    public void ZoomingInStopsAtFourTimes()
    {
        var zoom = PlaytestZoom.Fit;
        for (var i = 0; i < 20; i++)
        {
            zoom = zoom.ZoomAt(PlaytestTable.Width, PlaytestTable.Height, Notch);
        }

        Assert.Equal(PlaytestZoom.MaxScale, zoom.Scale);
        Assert.Equal(PlaytestTable.Width * (1 - zoom.Scale), zoom.OffsetX, 6);
    }

    // Suite: panning with the right button (feedback round 3, slice 22)
    [Fact]
    public void PanningMovesTheZoomedView()
    {
        var zoomed = PlaytestZoom.Fit.ZoomAt(PlaytestTable.Width / 2, PlaytestTable.Height / 2, Notch * 4);

        var panned = zoomed.PanBy(50, -30);

        Assert.Equal((zoomed.OffsetX + 50, zoomed.OffsetY - 30), (panned.OffsetX, panned.OffsetY));
        Assert.Equal(zoomed.Scale, panned.Scale);
    }

    [Fact]
    public void PanningNeverShowsBeyondTheTable()
    {
        var zoomed = PlaytestZoom.Fit.ZoomAt(PlaytestTable.Width / 2, PlaytestTable.Height / 2, Notch * 4);

        var panned = zoomed.PanBy(PlaytestTable.Width * 10, -PlaytestTable.Height * 10);

        Assert.Equal((0, PlaytestTable.Height * (1 - zoomed.Scale)), (panned.OffsetX, panned.OffsetY));
    }

    // verification
    [Fact]
    public void TheWholeTableDoesNotPan()
    {
        Assert.Equal(PlaytestZoom.Fit, PlaytestZoom.Fit.PanBy(100, 100));
    }

    [Fact]
    public async Task TheTablePansItsZoom()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        table.ZoomAt(500, 400, Notch * 3);
        var zoomed = table.Zoom;

        table.PanBy(-20, 10);

        Assert.Equal(zoomed.PanBy(-20, 10), table.Zoom);
    }

    [Fact]
    public void TheRightButtonPansTheBattlefield()
    {
        var view = System.IO.File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/PlaytestView.xaml"));

        Assert.Contains("PreviewMouseRightButtonDown=\"Battlefield_PreviewMouseRightButtonDown\"", view);
        Assert.Contains("ContextMenuOpening=\"Battlefield_ContextMenuOpening\"", view);
    }

    // Suite: the table
    [Fact]
    public async Task TheTableZoomsAtThePointer()
    {
        var table = await PlaytestTableTests.KeptTableAsync();

        table.ZoomAt(100, 100, Notch);

        Assert.Equal(PlaytestZoom.Fit.ZoomAt(100, 100, Notch), table.Zoom);
    }

    [Fact]
    public void TheBattlefieldFitsWithoutScrollBarsAndZoomsWithTheWheel()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/PlaytestView.xaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XNamespace wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        var table = view.Descendants().Single(element => (string?)element.Attribute(x + "Name") == "BattlefieldTable");
        var around = table.Ancestors().ToArray();

        Assert.DoesNotContain(around, element => element.Name == wpf + "ScrollViewer");
        Assert.Contains(around, element => element.Name == wpf + "Viewbox");
        Assert.Contains(around, element => (string?)element.Attribute("PreviewMouseWheel") == "Battlefield_PreviewMouseWheel");
        Assert.Contains("{Binding Zoom.Scale}", view.ToString());
    }
}
