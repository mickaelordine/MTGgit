using System.IO;
using System.Xml.Linq;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The piles row (command zone, library, graveyard, exile next to the hand) and the library panel opened by a
/// right click (#21 feedback, slice 12).
public sealed class PlaytestPilesTests
{

    // Suite: the piles
    [Fact]
    public async Task TheGraveyardPileShowsItsTopCard()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        table.ToGraveyardCommand.Execute(table.Hand[0]);
        var last = table.Hand[0].Card.InstanceId;

        table.ToGraveyardCommand.Execute(table.Hand[0]);

        Assert.Equal(last, table.GraveyardTop!.Card.InstanceId);
        Assert.Null(table.ExileTop);
    }

    // Suite: the library panel
    [Fact]
    public async Task RightClickingTheLibraryOpensItsPanel()
    {
        var table = await PlaytestTableTests.KeptTableAsync();

        table.OpenLibraryPanelCommand.Execute(null);

        Assert.True(table.IsLibraryPanelOpen);
    }

    [Fact]
    public async Task ALibraryActionClosesThePanel()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        table.OpenLibraryPanelCommand.Execute(null);

        table.MillCommand.Execute(null);

        Assert.False(table.IsLibraryPanelOpen);
    }

    // verification
    [Fact]
    public async Task ExileHasItsTopCardToo()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        var card = table.Hand[0].Card.InstanceId;

        table.ToExileCommand.Execute(table.Hand[0]);

        Assert.Equal(card, table.ExileTop!.Card.InstanceId);
    }

    [Fact]
    public async Task OpeningAListFromThePanelClosesIt()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        table.OpenLibraryPanelCommand.Execute(null);

        table.PeekCommand.Execute(null);

        Assert.False(table.IsLibraryPanelOpen);
    }

    // Suite: the view
    [Fact]
    public void ThePilesSitInTheBottomRowOutOfTheSidePanel()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/PlaytestView.xaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XElement Named(string name) => view.Descendants().Single(element => (string?)element.Attribute(x + "Name") == name);
        string?[] Zones(XElement element) => element.Descendants().Select(child => (string?)child.Attribute("Tag")).ToArray();
        string[] piles = ["Command", "Library", "Graveyard", "Exile"];

        Assert.All(piles, zone => Assert.Contains(zone, Zones(Named("Piles"))));
        Assert.All(piles, zone => Assert.DoesNotContain(zone, Zones(Named("SidePanel"))));
    }

    [Fact]
    public void AnEmptyPileDrawsNoCard()
    {
        var view = File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/PlaytestView.xaml"));

        Assert.Contains("<ContentPresenter Content=\"{Binding GraveyardTop}\" Style=\"{StaticResource PileTop}\"", view);
        Assert.Contains("<ContentPresenter Content=\"{Binding ExileTop}\" Style=\"{StaticResource PileTop}\"", view);
    }

    [Fact]
    public async Task AnEmptyGraveyardHasNoTopCard()
    {
        var table = await PlaytestTableTests.KeptTableAsync();

        Assert.Null(table.GraveyardTop);
    }

    [Fact]
    public void ClosingTheLibraryPanelGivesTheKeysBackToTheTable()
    {
        var view = File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/PlaytestView.xaml"));

        Assert.Contains("Closed=\"LibraryPanel_Closed\"", view);
    }

    [Fact]
    public void TheLibraryPanelOpensOnARightClick()
    {
        var view = File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/PlaytestView.xaml"));

        Assert.Contains("MouseRightButtonUp=\"Library_MouseRightButtonUp\"", view);
        Assert.Contains("IsOpen=\"{Binding IsLibraryPanelOpen", view);
        foreach (var command in new[] { "DrawMany", "Peek", "Mill", "Scry" })
        {
            Assert.Contains($"{{Binding {command}Command}}", view);
        }
    }

    // Suite: the main library actions at hand (feedback round 2, slice 16)
    [Fact]
    public void DrawShuffleAndSearchSitInTheSidePanelOutOfTheLibraryPanel()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/PlaytestView.xaml"));
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        XNamespace wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        string?[] Commands(XElement element) => element.Descendants().Select(child => (string?)child.Attribute("Command")).ToArray();
        var side = view.Descendants().Single(element => (string?)element.Attribute(x + "Name") == "SidePanel");
        var libraryPanel = view.Descendants(wpf + "Popup").Single(popup => ((string?)popup.Attribute("IsOpen"))?.Contains("IsLibraryPanelOpen") == true);
        string[] main = ["{Binding DrawCommand}", "{Binding ShuffleCommand}", "{Binding SearchCommand}"];

        Assert.All(main, command => Assert.Contains(command, Commands(side)));
        Assert.All(main, command => Assert.DoesNotContain(command, Commands(libraryPanel)));
        Assert.Contains("{Binding DrawManyCommand}", Commands(libraryPanel));
    }

    // Suite: hand size (feedback round 3, slice 23)
    [Fact]
    public async Task TheHandShowsHowManyCardsItHolds()
    {
        var table = await PlaytestTableTests.KeptTableAsync();
        var kept = table.HandCount;

        table.DrawCommand.Execute(null);

        Assert.Equal(7, kept);
        Assert.Equal(8, table.HandCount);
    }

    [Fact]
    public void TheHandHeaderShowsItsSize()
    {
        var view = File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/PlaytestView.xaml"));

        Assert.Contains("Text=\"{Binding HandCount, StringFormat=Hand ({0})}\"", view);
    }
}
