using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

public sealed class CommanderSelectionTests
{
    [Fact]
    public void AppStartsWithoutADeckAndTheColorlessTheme()
    {
        var harness = new UiHarness();

        var viewModel = harness.CreateMainViewModel();

        Assert.Null(harness.Session.Deck);
        Assert.False(viewModel.HasDeck);
        Assert.Equal([ColorIdentity.Parse("")], harness.Theme.Applied);
    }

    [Fact]
    public async Task CommanderSearchLooksOnlyAtCommandersOfAnyIdentity()
    {
        var harness = new UiHarness();
        harness.Search.Catalog.AddRange([Cards.Atraxa, Cards.Card("Atraxa's Sol Ring", "")]);
        var viewModel = harness.CreateMainViewModel();

        viewModel.PrimaryCommander.Query = "atraxa";
        await viewModel.PrimaryCommander.SearchCommand.ExecuteAsync(null);

        var call = Assert.Single(harness.Search.Calls);
        Assert.True(call.OnlyCommanders);
        Assert.False(call.EnforceColorIdentity);
        Assert.Equal([Cards.Atraxa], viewModel.PrimaryCommander.Results);
    }

    [Fact]
    public async Task BlankCommanderQueryDoesNotSearchAndClearsResults()
    {
        var harness = new UiHarness();
        harness.Search.Catalog.Add(Cards.Atraxa);
        var viewModel = harness.CreateMainViewModel();
        viewModel.PrimaryCommander.Query = "atraxa";
        await viewModel.PrimaryCommander.SearchCommand.ExecuteAsync(null);

        viewModel.PrimaryCommander.Query = "   ";
        await viewModel.PrimaryCommander.SearchCommand.ExecuteAsync(null);

        Assert.Single(harness.Search.Calls);
        Assert.Empty(viewModel.PrimaryCommander.Results);
    }

    [Fact]
    public async Task SelectingACommanderStartsADeckLedByIt()
    {
        var harness = new UiHarness();

        var viewModel = await UiHarness.WithCommanderAsync(harness, Cards.Brago);

        var deck = Assert.IsType<Deck>(harness.Session.Deck);
        Assert.Equal("Brago, King Eternal", deck.PrimaryCommander.Name);
        Assert.Equal(ColorIdentity.Parse("W,U"), deck.EffectiveColorIdentity);
        Assert.True(viewModel.HasDeck);
        Assert.Empty(viewModel.PrimaryCommander.Results);
    }

    [Fact]
    public async Task HeaderShowsTheCommanderAndTheIdentityName()
    {
        var harness = new UiHarness();

        var viewModel = await UiHarness.WithCommanderAsync(harness, Cards.Brago);

        Assert.Equal("Brago, King Eternal", viewModel.HeaderTitle);
        Assert.Equal("Azorius", viewModel.IdentityName);
    }

    [Fact]
    public async Task SelectingACommanderSwitchesTheThemeToItsIdentity()
    {
        var harness = new UiHarness();

        await UiHarness.WithCommanderAsync(harness, Cards.Korvold);

        Assert.Equal(ColorIdentity.Parse("B,R,G"), harness.Theme.Applied[^1]);
    }

    [Fact]
    public void HeaderInvitesToChooseACommanderWhenNoDeckIsOpen()
    {
        var viewModel = new UiHarness().CreateMainViewModel();

        Assert.Equal("Choose a Commander", viewModel.HeaderTitle);
        Assert.Equal("Colorless", viewModel.IdentityName);
    }
}
