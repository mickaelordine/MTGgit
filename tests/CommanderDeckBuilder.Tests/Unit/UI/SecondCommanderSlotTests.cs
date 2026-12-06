using CommanderDeckBuilder.Core;
using static CommanderDeckBuilder.Tests.Cards;

namespace CommanderDeckBuilder.Tests;

public sealed class SecondCommanderSlotTests
{
    [Fact]
    public async Task APartnerCommanderOpensTheSecondSlot()
    {
        var harness = new UiHarness();

        var viewModel = await UiHarness.WithCommanderAsync(harness, Tymna);

        Assert.True(viewModel.IsSecondCommanderAvailable);
    }

    [Fact]
    public async Task ACommanderWithoutPairingKeepsTheSecondSlotClosed()
    {
        var harness = new UiHarness();

        var viewModel = await UiHarness.WithCommanderAsync(harness, Krenko);

        Assert.False(viewModel.IsSecondCommanderAvailable);
        Assert.False(new UiHarness().CreateMainViewModel().IsSecondCommanderAvailable);
    }

    [Fact]
    public async Task SecondSlotOffersOnlyValidPartners()
    {
        var harness = new UiHarness();
        harness.Search.Catalog.AddRange([Kraum, Krenko, Pir]);
        var viewModel = await UiHarness.WithCommanderAsync(harness, Tymna);

        viewModel.SecondaryCommander.Query = "a";
        await viewModel.SecondaryCommander.SearchCommand.ExecuteAsync(null);

        Assert.Equal([Kraum], viewModel.SecondaryCommander.Results);
    }

    [Fact]
    public async Task ChoosingAPartnerCombinesTheIdentitiesAndTheHeader()
    {
        var harness = new UiHarness();
        var viewModel = await UiHarness.WithCommanderAsync(harness, Tymna);

        await ChooseSecondAsync(harness, viewModel, Kraum);

        var deck = harness.Session.Deck!;
        Assert.Equal("Kraum, Ludevic's Opus", deck.SecondaryCommander!.Name);
        Assert.Equal(DeckCommanderMechanic.Partner, deck.SecondaryCommander.Mechanic);
        Assert.Equal(ColorIdentity.Parse("W,U,B,R"), deck.EffectiveColorIdentity);
        Assert.Equal(ColorIdentity.Parse("W,U,B,R"), harness.Theme.Applied[^1]);
        Assert.Equal("Tymna the Weaver + Kraum, Ludevic's Opus", viewModel.HeaderTitle);
        Assert.Equal("Yore", viewModel.IdentityName);
    }

    [Fact]
    public async Task ABackgroundJoinsAChooseABackgroundCommander()
    {
        var harness = new UiHarness();
        var viewModel = await UiHarness.WithCommanderAsync(harness, Wilson);

        await ChooseSecondAsync(harness, viewModel, RaisedByGiants);

        Assert.Equal(DeckCommanderMechanic.Background, harness.Session.Deck!.SecondaryCommander!.Mechanic);
    }

    [Fact]
    public async Task RemovingTheSecondCommanderRestoresThePrimaryIdentity()
    {
        var harness = new UiHarness();
        var viewModel = await UiHarness.WithCommanderAsync(harness, Tymna);
        await ChooseSecondAsync(harness, viewModel, Kraum);

        viewModel.RemoveSecondCommanderCommand.Execute(null);

        Assert.Null(harness.Session.Deck!.SecondaryCommander);
        Assert.Equal(ColorIdentity.Parse("W,B"), harness.Theme.Applied[^1]);
        Assert.Equal("Tymna the Weaver", viewModel.HeaderTitle);
        Assert.Equal(string.Empty, viewModel.SecondaryCommander.Query);
    }

    [Fact]
    public async Task ChangingThePrimaryToAnIncompatibleCommanderDropsTheSecond()
    {
        var harness = new UiHarness();
        var viewModel = await UiHarness.WithCommanderAsync(harness, Tymna);
        await ChooseSecondAsync(harness, viewModel, Kraum);

        await CommanderChangeTests.ChooseCommanderAsync(harness, viewModel, Krenko);

        Assert.Null(harness.Session.Deck!.SecondaryCommander);
        Assert.False(viewModel.IsSecondCommanderAvailable);
        Assert.Equal(ColorIdentity.Parse("R"), harness.Theme.Applied[^1]);
    }

    [Fact]
    public async Task ChangingThePrimaryToAnotherPartnerKeepsTheSecond()
    {
        var harness = new UiHarness();
        var viewModel = await UiHarness.WithCommanderAsync(harness, Tymna);
        await ChooseSecondAsync(harness, viewModel, Kraum);

        await CommanderChangeTests.ChooseCommanderAsync(harness, viewModel, Thrasios);

        Assert.Equal("Kraum, Ludevic's Opus", harness.Session.Deck!.SecondaryCommander!.Name);
        Assert.Equal(ColorIdentity.Parse("U,R,G"), harness.Theme.Applied[^1]);
    }

    private static async Task ChooseSecondAsync(UiHarness harness, UI.MainWindowViewModel viewModel, CardSearchResult second)
    {
        harness.Search.Catalog.Add(second);
        viewModel.SecondaryCommander.Query = second.Name;
        await viewModel.SecondaryCommander.SearchCommand.ExecuteAsync(null);
        viewModel.SecondaryCommander.SelectCommand.Execute(viewModel.SecondaryCommander.Results.Single(result => result == second));
    }
}
