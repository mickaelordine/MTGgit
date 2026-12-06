using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;
using static CommanderDeckBuilder.Tests.Cards;

namespace CommanderDeckBuilder.Tests;

/// \brief "Create a new deck": the Commander (and its pair) is chosen once, in a dialog, with the deck name.
public sealed class NewDeckTests
{
    [Fact]
    public async Task CommanderSearchLooksOnlyAtCommandersOfAnyIdentity()
    {
        var harness = new UiHarness();
        harness.Search.Catalog.AddRange([Atraxa, Card("Atraxa's Sol Ring", "")]);
        var dialog = harness.CreateNewDeck();

        dialog.PrimaryCommander.Query = "atraxa";
        await SearchedAsync(harness, dialog.PrimaryCommander);

        var call = Assert.Single(harness.Search.Calls);
        Assert.True(call.OnlyCommanders);
        Assert.False(call.EnforceColorIdentity);
        Assert.Equal([Atraxa], dialog.PrimaryCommander.Results);
    }

    [Fact]
    public async Task BlankCommanderQueryDoesNotSearchAndClearsResults()
    {
        var harness = new UiHarness();
        harness.Search.Catalog.Add(Atraxa);
        var dialog = harness.CreateNewDeck();
        dialog.PrimaryCommander.Query = "atraxa";
        await SearchedAsync(harness, dialog.PrimaryCommander);

        dialog.PrimaryCommander.Query = "   ";
        await SearchedAsync(harness, dialog.PrimaryCommander);

        Assert.Single(harness.Search.Calls);
        Assert.Empty(dialog.PrimaryCommander.Results);
    }

    [Fact]
    public async Task ChoosingTheCommanderNamesTheDeckAfterIt()
    {
        var harness = new UiHarness();
        var dialog = harness.CreateNewDeck();
        Assert.False(dialog.CanCreate);

        await ChooseAsync(harness, dialog.PrimaryCommander, Brago);

        Assert.Equal(Brago, dialog.PrimaryCard);
        Assert.Equal("Brago, King Eternal", dialog.Name);
        Assert.True(dialog.CanCreate);
    }

    [Fact]
    public async Task APartnerCommanderOpensTheSecondSlotAndANonPartnerDoesNot()
    {
        var harness = new UiHarness();
        var withPartner = harness.CreateNewDeck();
        var withoutPartner = harness.CreateNewDeck();

        await ChooseAsync(harness, withPartner.PrimaryCommander, Tymna);
        await ChooseAsync(harness, withoutPartner.PrimaryCommander, Krenko);

        Assert.True(withPartner.IsSecondCommanderAvailable);
        Assert.False(withoutPartner.IsSecondCommanderAvailable);
        Assert.False(harness.CreateNewDeck().IsSecondCommanderAvailable);
    }

    [Fact]
    public async Task SecondSlotOffersOnlyValidPartners()
    {
        var harness = new UiHarness();
        harness.Search.Catalog.AddRange([Kraum, Krenko, Pir]);
        var dialog = harness.CreateNewDeck();
        await ChooseAsync(harness, dialog.PrimaryCommander, Tymna);

        dialog.SecondaryCommander.Query = "a";
        await SearchedAsync(harness, dialog.SecondaryCommander);

        Assert.Equal([Kraum], dialog.SecondaryCommander.Results);
    }

    [Fact]
    public async Task ChoosingAPartnerNamesTheDeckAfterThePair()
    {
        var harness = new UiHarness();
        var dialog = harness.CreateNewDeck();
        await ChooseAsync(harness, dialog.PrimaryCommander, Tymna);

        await ChooseAsync(harness, dialog.SecondaryCommander, Kraum);

        Assert.Equal(Kraum, dialog.SecondaryCard);
        Assert.Equal("Tymna the Weaver + Kraum, Ludevic's Opus", dialog.Name);
        Assert.Equal("Yore", dialog.IdentityName);
    }

    [Fact]
    public async Task ABackgroundJoinsAChooseABackgroundCommander()
    {
        var harness = new UiHarness();
        harness.Search.Catalog.AddRange([RaisedByGiants, Kraum]);
        var dialog = harness.CreateNewDeck();
        await ChooseAsync(harness, dialog.PrimaryCommander, Wilson);

        dialog.SecondaryCommander.Query = "a";
        await SearchedAsync(harness, dialog.SecondaryCommander);

        Assert.Equal([RaisedByGiants], dialog.SecondaryCommander.Results);
    }

    [Fact]
    public async Task RemovingTheSecondCommanderNamesTheDeckAfterThePrimaryAgain()
    {
        var harness = new UiHarness();
        var dialog = harness.CreateNewDeck();
        await ChooseAsync(harness, dialog.PrimaryCommander, Tymna);
        await ChooseAsync(harness, dialog.SecondaryCommander, Kraum);

        dialog.RemoveSecondCommanderCommand.Execute(null);

        Assert.Null(dialog.SecondaryCard);
        Assert.Equal("", dialog.SecondaryCommander.Query);
        Assert.Equal("Tymna the Weaver", dialog.Name);
    }

    [Fact]
    public async Task ChangingThePrimaryToAnIncompatibleCommanderDropsTheSecond()
    {
        var harness = new UiHarness();
        var dialog = harness.CreateNewDeck();
        await ChooseAsync(harness, dialog.PrimaryCommander, Tymna);
        await ChooseAsync(harness, dialog.SecondaryCommander, Kraum);

        await ChooseAsync(harness, dialog.PrimaryCommander, Krenko);

        Assert.Null(dialog.SecondaryCard);
        Assert.False(dialog.IsSecondCommanderAvailable);
        Assert.Equal("Krenko, Mob Boss", dialog.Name);
    }

    [Fact]
    public async Task ChangingThePrimaryToAnotherPartnerKeepsTheSecond()
    {
        var harness = new UiHarness();
        var dialog = harness.CreateNewDeck();
        await ChooseAsync(harness, dialog.PrimaryCommander, Tymna);
        await ChooseAsync(harness, dialog.SecondaryCommander, Kraum);

        await ChooseAsync(harness, dialog.PrimaryCommander, Thrasios);

        Assert.Equal(Kraum, dialog.SecondaryCard);
    }

    [Fact]
    public async Task ANameTypedByTheUserIsKeptWhenTheCommandersChange()
    {
        var harness = new UiHarness();
        var dialog = harness.CreateNewDeck();
        await ChooseAsync(harness, dialog.PrimaryCommander, Tymna);

        dialog.Name = "Partner storm";
        await ChooseAsync(harness, dialog.SecondaryCommander, Kraum);

        Assert.Equal("Partner storm", dialog.Name);
    }

    [Fact]
    public async Task ADeckNeedsANameToBeCreated()
    {
        var harness = new UiHarness();
        var dialog = harness.CreateNewDeck();
        await ChooseAsync(harness, dialog.PrimaryCommander, Krenko);

        dialog.Name = "   ";

        Assert.False(dialog.CanCreate);
    }

    [Fact]
    public async Task CreatingTheDeckOpensItInTheBuilderSavedAndThemed()
    {
        var harness = new UiHarness();
        var shell = harness.CreateShell();
        await shell.Home.Loading;
        harness.Dialogs.OnNewDeck = dialog =>
        {
            dialog.PrimaryCommander.SelectCommand.Execute(Tymna);
            dialog.SecondaryCommander.SelectCommand.Execute(Kraum);
            dialog.Name = "  Partner storm  ";
            return true;
        };

        await shell.Home.NewDeckCommand.ExecuteAsync(null);
        await harness.Session.PendingSave;

        Assert.Same(shell.Builder, shell.CurrentPage);
        var deck = harness.Session.Deck!;
        Assert.Equal("Tymna the Weaver", deck.PrimaryCommander.Name);
        Assert.Equal(DeckCommanderMechanic.Partner, deck.SecondaryCommander!.Mechanic);
        Assert.False(deck.IsDirty);
        Assert.Equal(ColorIdentity.Parse("W,U,B,R"), harness.Theme.Applied[^1]);
        Assert.Equal("Partner storm", harness.Session.DeckName);
        Assert.Equal("Partner storm", Assert.Single(harness.Decks.Saved.Values).Name);
    }

    [Fact]
    public async Task CancellingTheDialogStaysOnTheHome()
    {
        var harness = new UiHarness();
        var shell = harness.CreateShell();
        await shell.Home.Loading;
        harness.Dialogs.OnNewDeck = _ => false;

        await shell.Home.NewDeckCommand.ExecuteAsync(null);

        Assert.Same(shell.Home, shell.CurrentPage);
        Assert.Null(harness.Session.Deck);
        Assert.Empty(harness.Decks.Saved);
    }

    [Fact]
    public void TheBuilderNoLongerOffersToChangeTheCommander()
    {
        var builder = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));

        Assert.DoesNotContain(builder.Descendants().Attributes(), attribute => attribute.Value.Contains("PrimaryCommander")
            || attribute.Value.Contains("SecondaryCommander"));
    }

    [Fact]
    public async Task TheCommanderSearchSuggestsAfterAShortPauseInTyping()
    {
        var harness = new UiHarness();
        harness.Search.Catalog.Add(Atraxa);
        var dialog = harness.CreateNewDeck();

        dialog.PrimaryCommander.Query = "atr";
        dialog.PrimaryCommander.Query = "atraxa";
        Assert.Empty(harness.Search.Calls);

        await SearchedAsync(harness, dialog.PrimaryCommander);

        Assert.Equal("atraxa", Assert.Single(harness.Search.Calls).Query);
        Assert.Equal([Atraxa], dialog.PrimaryCommander.Results);
    }

    [Fact]
    public async Task PickingACommanderClosesTheSuggestionsWithoutSearchingAgain()
    {
        var harness = new UiHarness();
        var dialog = harness.CreateNewDeck();

        await ChooseAsync(harness, dialog.PrimaryCommander, Atraxa);
        harness.Time.Advance(CardSearchViewModel.DebounceDelay);
        await dialog.PrimaryCommander.CurrentSearch;

        Assert.Single(harness.Search.Calls);
        Assert.Empty(dialog.PrimaryCommander.Results);
        Assert.Equal(Atraxa.Name, dialog.PrimaryCommander.Query);
    }

    [Fact]
    public void TheDialogHasNoSearchButton()
    {
        var window = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/NewDeckWindow.xaml"));

        Assert.DoesNotContain(window.Descendants().Attributes(), attribute => attribute.Value.Contains("SearchCommand"));
        Assert.DoesNotContain(window.Descendants().Attributes(), attribute => attribute.Name.LocalName == "Content" && attribute.Value == "Search");
    }

    /// \brief Lets the slot's typing pause elapse and waits for its search.
    internal static async Task SearchedAsync(UiHarness harness, CommanderSlotViewModel slot)
    {
        harness.Time.Advance(CardSearchViewModel.DebounceDelay);
        await slot.CurrentSearch;
    }

    internal static async Task ChooseAsync(UiHarness harness, CommanderSlotViewModel slot, CardSearchResult commander)
    {
        if (!harness.Search.Catalog.Contains(commander))
        {
            harness.Search.Catalog.Add(commander);
        }

        slot.Query = commander.Name;
        await SearchedAsync(harness, slot);
        slot.SelectCommand.Execute(slot.Results.Single(result => result == commander));
    }
}
