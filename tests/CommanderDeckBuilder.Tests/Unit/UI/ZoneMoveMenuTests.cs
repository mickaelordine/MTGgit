using System.Xml.Linq;
using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief The right-click menu never offers to move a card to the zone it is already in (round 12, R2).
public sealed class ZoneMoveMenuTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardSearchResult Shock = Cards.Card("Shock", "R", "Instant");

    [Fact]
    public async Task ACardCannotBeMovedToTheZoneItIsAlreadyIn()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, Shock);
        var entry = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single();

        Assert.False(main.Zones.MoveToMainboardCommand.CanExecute(entry));
        Assert.True(main.Zones.MoveToSideboardCommand.CanExecute(entry));
        Assert.True(main.Zones.MoveToConsideringCommand.CanExecute(entry));

        main.Zones.MoveToSideboardCommand.Execute(entry);
        var moved = DeckZonesViewModelTests.Entries(main, DeckZone.Sideboard).Single();

        Assert.True(main.Zones.MoveToMainboardCommand.CanExecute(moved));
        Assert.False(main.Zones.MoveToSideboardCommand.CanExecute(moved));
        Assert.True(main.Zones.MoveToConsideringCommand.CanExecute(moved));
    }

    [Fact]
    public void TheMoveItemsThatCannotRunAreHiddenNotGreyedOut()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));
        var moves = view.Descendants(Presentation + "MenuItem")
            .Where(item => ((string?)item.Attribute("Header"))?.StartsWith("Move to ", StringComparison.Ordinal) == true)
            .ToArray();

        Assert.Equal(3, moves.Length);
        Assert.All(moves, item => Assert.Equal("{StaticResource HiddenWhenDisabledMenuItem}", (string?)item.Attribute("Style")));
        var style = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/Themes/Controls.xaml")).Descendants(Presentation + "Style")
            .Single(element => (string?)element.Attribute(XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml") + "Key") == "HiddenWhenDisabledMenuItem");
        var trigger = Assert.Single(style.Descendants(Presentation + "Trigger"));
        Assert.Equal(("IsEnabled", "False"), ((string?)trigger.Attribute("Property"), (string?)trigger.Attribute("Value")));
        var setter = Assert.Single(trigger.Elements(Presentation + "Setter"));
        Assert.Equal(("Visibility", "Collapsed"), ((string?)setter.Attribute("Property"), (string?)setter.Attribute("Value")));
    }
}
