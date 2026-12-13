using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The cards of every tab can be ordered by mana value, name or price, ascending or descending; the controls sit
/// above the deck, where Bulk add was (round 9, R3, R5).
public sealed class CardOrderTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");
    private static readonly CardSearchResult Signet = Cards.Card("Arcane Signet", "");
    private static readonly CardSearchResult Crypt = Cards.Card("Mana Crypt", "");

    [Fact]
    public void TheZonesStartInManaValueOrderAscendingAndOfferThreeOrders()
    {
        var zones = new UiHarness().CreateZones();

        Assert.Equal(DeckCardOrder.ManaValue, zones.SortOrder);
        Assert.False(zones.SortDescending);
        Assert.Equal(
            [(DeckCardOrder.ManaValue, "Mana value"), (DeckCardOrder.Name, "Name"), (DeckCardOrder.Price, "Price")],
            zones.SortOptions.Select(option => (option.Order, option.Label)));
    }

    [Fact]
    public async Task NameDescendingReordersEveryTab()
    {
        var (harness, main) = await OpenAsync();

        main.Zones.SortOrder = DeckCardOrder.Name;
        main.Zones.SortDescending = true;
        await main.Zones.SortUpdate;

        Assert.Equal(["Sol Ring", "Mana Crypt", "Arcane Signet"], Artifacts(main));
    }

    [Fact]
    public async Task PriceOrderUsesThePriceOfTheSelectedPrintingsAndKeepsCardsWithoutAPriceLast()
    {
        var (harness, main) = await OpenAsync();

        main.Zones.SortOrder = DeckCardOrder.Price;
        await main.Zones.SortUpdate;
        Assert.Equal(["Sol Ring", "Mana Crypt", "Arcane Signet"], Artifacts(main));

        main.Zones.ToggleSortDirectionCommand.Execute(null);
        await main.Zones.SortUpdate;
        Assert.True(main.Zones.SortDescending);
        Assert.Equal(["Mana Crypt", "Sol Ring", "Arcane Signet"], Artifacts(main));
    }

    [Fact]
    public async Task TheDollarPriceIsUsedWhenTheEuroPriceIsMissing()
    {
        var (harness, main) = await OpenAsync();
        var vault = Cards.Card("Mana Vault", "");
        harness.Session.AddToMainboard(vault, harness.Printings.Add(vault, "TST", "4", new DateOnly(2024, 1, 1), new CardPrice(null, 50m)));

        main.Zones.SortOrder = DeckCardOrder.Price;
        main.Zones.SortDescending = true;
        await main.Zones.SortUpdate;

        Assert.Equal(["Mana Crypt", "Mana Vault", "Sol Ring", "Arcane Signet"], Artifacts(main));
    }

    [Fact]
    public async Task ACardAddedWhileOrderedByPriceGetsItsPlace()
    {
        var (harness, main) = await OpenAsync();
        main.Zones.SortOrder = DeckCardOrder.Price;
        main.Zones.SortDescending = true;
        await main.Zones.SortUpdate;
        var vault = Cards.Card("Mana Vault", "");

        harness.Session.AddToMainboard(vault, harness.Printings.Add(vault, "TST", "4", new DateOnly(2024, 1, 1), new CardPrice(500m, null)));
        await main.Zones.SortUpdate;

        Assert.Equal(["Mana Vault", "Mana Crypt", "Sol Ring", "Arcane Signet"], Artifacts(main));
    }

    [Fact]
    public async Task UnreadablePricesStillOrderTheCardsAndSaySo()
    {
        var (harness, main) = await OpenAsync();
        harness.Printings.PricesFailure = new InvalidOperationException("database is locked");

        main.Zones.SortOrder = DeckCardOrder.Price;
        await main.Zones.SortUpdate;

        Assert.Equal(["Arcane Signet", "Mana Crypt", "Sol Ring"], Artifacts(main));
        Assert.Equal("Prices could not be read: database is locked", main.Zones.ErrorMessage);
    }

    [Fact]
    public void TheOrderControlsSitAboveTheDeckWhereBulkAddWas()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));
        var bar = view.Descendants(Presentation + "StackPanel")
            .Single(panel => panel.Elements().Any(element => (string?)element.Attribute("IsChecked") == "{Binding Zones.TagsEnabled}"));

        var order = Assert.Single(bar.Elements(Presentation + "ComboBox"));
        Assert.Equal("{Binding Zones.SortOptions}", (string?)order.Attribute("ItemsSource"));
        Assert.Equal("{Binding Zones.SortOrder}", (string?)order.Attribute("SelectedValue"));
        Assert.Equal("Order", (string?)order.Attribute("SelectedValuePath"));
        Assert.Equal("Label", (string?)order.Attribute("DisplayMemberPath"));
        var direction = Assert.Single(bar.Elements(Presentation + "Button"), button => (string?)button.Attribute("Command") == "{Binding Zones.ToggleSortDirectionCommand}");
        Assert.Equal("{Binding Zones.SortDirectionSymbol}", (string?)direction.Attribute("Content"));
        Assert.DoesNotContain(bar.Elements(), element => (string?)element.Attribute("Command") == "{Binding BulkEditCommand}");
    }

    [Fact]
    public void TheDirectionSymbolFollowsTheDirection()
    {
        var zones = new UiHarness().CreateZones();

        Assert.Equal("↑", zones.SortDirectionSymbol);
        zones.SortDescending = true;
        Assert.Equal("↓", zones.SortDirectionSymbol);
    }

    private static async Task<(UiHarness Harness, MainWindowViewModel Main)> OpenAsync()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.Session.AddToMainboard(SolRing, harness.Printings.Add(SolRing, "TST", "1", new DateOnly(2024, 1, 1), new CardPrice(1.5m, 2m)));
        harness.Session.AddToMainboard(Signet, harness.Printings.Add(Signet, "TST", "2", new DateOnly(2024, 1, 1)));
        harness.Session.AddToMainboard(Crypt, harness.Printings.Add(Crypt, "TST", "3", new DateOnly(2024, 1, 1), new CardPrice(150m, 170m)));
        return (harness, main);
    }

    private static string[] Artifacts(MainWindowViewModel main) =>
        DeckZonesViewModelTests.Tab(main, DeckZone.Mainboard).Groups.Single(group => group.Name == "Artifact")
            .Entries.Select(entry => entry.CardName).ToArray();
}
