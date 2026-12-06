using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief "Add more…" adds one or more copies at once, from a deck entry or from a search result.
public sealed class AddMoreTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardSearchResult Mountain = Cards.Card("Mountain", "", "Basic Land — Mountain");

    [Fact]
    public async Task AnEntryGetsTheTypedNumberOfExtraCopies()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, Mountain);
        var entry = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single();
        string? asked = null;
        harness.Dialogs.OnAskText = (title, initial) => { asked = title; return " 9 "; };

        main.Zones.AddMoreCommand.Execute(entry);

        Assert.Equal("How many copies of Mountain to add?", asked);
        Assert.Equal(10, entry.Quantity);
        Assert.Null(main.Zones.ErrorMessage);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("100")]
    public async Task AnInvalidNumberAddsNothingAndExplainsWhy(string typed)
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, Mountain);
        var entry = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single();
        harness.Dialogs.OnAskText = (_, _) => typed;

        main.Zones.AddMoreCommand.Execute(entry);

        Assert.Equal(1, entry.Quantity);
        Assert.Equal("Type a whole number from 1 to 99.", main.Zones.ErrorMessage);
    }

    [Fact]
    public async Task TheNextActionClearsTheRefusalMessage()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, Mountain);
        var entry = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single();
        harness.Dialogs.OnAskText = (_, _) => "abc";
        main.Zones.AddMoreCommand.Execute(entry);

        main.Zones.IncrementCommand.Execute(entry);

        Assert.Null(main.Zones.ErrorMessage);
    }

    [Fact]
    public async Task CancellingAddsNothing()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, Mountain);
        var entry = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single();

        main.Zones.AddMoreCommand.Execute(entry);

        Assert.Equal(1, entry.Quantity);
        Assert.Null(main.Zones.ErrorMessage);
    }

    [Fact]
    public async Task ASearchResultIsAddedWithTheTypedNumberOfCopies()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.Printings.Add(Mountain, "UST", "215", new DateOnly(2017, 12, 8));
        harness.Dialogs.OnAskText = (_, _) => "12";

        await main.CardSearch.AddMoreCommand.ExecuteAsync(Mountain);

        var entry = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single();
        Assert.Equal(("Mountain", 12), (entry.CardName, entry.Quantity));
        Assert.Equal(string.Empty, main.CardSearch.Query);
    }

    [Fact]
    public async Task AnInvalidNumberForASearchResultAddsNothing()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.Printings.Add(Mountain, "UST", "215", new DateOnly(2017, 12, 8));
        harness.Dialogs.OnAskText = (_, _) => "many";

        await main.CardSearch.AddMoreCommand.ExecuteAsync(Mountain);

        Assert.Empty(DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard));
        Assert.Equal("Type a whole number from 1 to 99.", main.CardSearch.StatusMessage);
    }

    [Fact]
    public void BothMenusOfferAddMore()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));

        var items = view.Descendants(Presentation + "MenuItem").Where(item => (string?)item.Attribute("Header") == "Add more…").ToArray();
        Assert.Contains(items, item => (string?)item.Attribute("Command") == "{Binding Zones.AddMoreCommand}");
        Assert.Contains(items, item => (string?)item.Attribute("Command") == "{Binding CardSearch.AddMoreCommand}");
    }
}
