using System.Xml.Linq;

namespace CommanderDeckBuilder.Tests;

/// \brief Deck entry actions live in a right-click menu instead of buttons on every row.
public sealed class EntryContextMenuTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public void RightClickingAnEntryOffersEveryActionInOrder()
    {
        var menu = Assert.Single(EntryTemplate().Descendants(Presentation + "ContextMenu"));

        var items = menu.Elements(Presentation + "MenuItem")
            .Select(item => ((string?)item.Attribute("Header"), (string?)item.Attribute("Command")))
            .ToArray();

        Assert.Equal(
            [
                ("Printing…", "{Binding Zones.ChangePrintingCommand}"),
                ("+ Add a copy", "{Binding Zones.IncrementCommand}"),
                ("Add more…", "{Binding Zones.AddMoreCommand}"),
                ("− Remove a copy", "{Binding Zones.DecrementCommand}"),
                ("Move to Mainboard", "{Binding Zones.MoveToMainboardCommand}"),
                ("Move to Sideboard", "{Binding Zones.MoveToSideboardCommand}"),
                ("Move to Considering", "{Binding Zones.MoveToConsideringCommand}"),
                ("✕ Remove from deck", "{Binding Zones.RemoveCommand}"),
            ],
            items.Where(item => item.Item1 is not ("Add Tag…" or "Copy card name")));
        Assert.All(menu.Elements(Presentation + "MenuItem"), item => Assert.Equal(
            "{Binding PlacementTarget.DataContext, RelativeSource={RelativeSource AncestorType=ContextMenu}}",
            (string?)item.Attribute("CommandParameter")));
    }

    [Fact]
    public void TheMenuReachesTheBuilderThroughItsPlacementTarget()
    {
        var template = EntryTemplate();

        var row = template.Element(Presentation + "Border")!;
        Assert.Equal("{Binding DataContext, RelativeSource={RelativeSource AncestorType=local:DeckBuilderView}}", (string?)row.Attribute("Tag"));
        var menu = Assert.Single(template.Descendants(Presentation + "ContextMenu"));
        Assert.Equal("{Binding PlacementTarget.Tag, RelativeSource={RelativeSource Self}}", (string?)menu.Attribute("DataContext"));
    }

    [Fact]
    public void RowsNoLongerCarryActionButtons()
    {
        Assert.Empty(EntryTemplate().Descendants(Presentation + "Button"));
    }

    private static XElement EntryTemplate() =>
        XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"))
            .Descendants(Presentation + "DataTemplate")
            .Single(template => (string?)template.Attribute(XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml") + "Key") == "DeckEntryTemplate");
}
