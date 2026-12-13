using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Double-faced cards can be flipped (transformed) on the playtest table too (round 18, R3).
public sealed class PlaytestTransformTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public async Task ADoubleFacedCardShowsItsBackWhenTransformedAndItsFrontAgain()
    {
        var (table, printing) = await TableWithDoubleFacedCommanderAsync();
        var commander = table.Command[0];
        Assert.True(commander.CanTransform);

        table.TransformCommand.Execute(commander);

        Assert.True(table.Command[0].Card.Transformed);
        Assert.Equal(FakeImageCacheService.BackPathFor(printing.ScryfallId), table.Command[0].ImagePath);
        table.HoverCommand.Execute(table.Command[0]);
        Assert.Equal(FakeImageCacheService.BackPathFor(printing.ScryfallId), table.HoveredImagePath);

        table.TransformCommand.Execute(table.Command[0]);

        Assert.Equal(FakeImageCacheService.PathFor(printing.ScryfallId), table.Command[0].ImagePath);
    }

    [Fact]
    public async Task ASingleFacedCardCannotBeTransformed()
    {
        var (table, _) = await TableWithDoubleFacedCommanderAsync();
        var card = table.Hand[0];
        Assert.False(card.CanTransform);

        table.TransformCommand.Execute(card);

        Assert.False(table.Hand[0].Card.Transformed);
        Assert.Equal(card.ImagePath, table.Hand[0].ImagePath);
    }

    [Fact]
    public void TheCardMenuOffersTransformOnlyForADoubleFacedCard()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/PlaytestView.xaml"));

        var item = view.Descendants(Presentation + "MenuItem").Single(menu => (string?)menu.Attribute("Command") == "{Binding TransformCommand}");

        Assert.Contains("CanTransform", (string?)item.Attribute("Visibility"));
    }

    private static async Task<(PlaytestViewModel Table, CardPrinting Printing)> TableWithDoubleFacedCommanderAsync()
    {
        var harness = new UiHarness();
        var shell = harness.CreateShell();
        var printing = harness.Printings.Add(Cards.Krenko, "DDT", "52", new DateOnly(2016, 11, 11), doubleFaced: true);
        await harness.Session.CreateDeckAsync("Goblins", Cards.Krenko, null);
        foreach (var number in Enumerable.Range(1, 20))
        {
            DeckZonesViewModelTests.Add(harness, Cards.Card($"Mountain {number}", "", "Basic Land — Mountain"));
        }

        shell.Builder.PlaytestCommand.Execute(null);
        var table = (PlaytestViewModel)shell.CurrentPage!;
        await table.ImagesLoaded;
        table.KeepCommand.Execute(null);
        return (table, printing);
    }
}
