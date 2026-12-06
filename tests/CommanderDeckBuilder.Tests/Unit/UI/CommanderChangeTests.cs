using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

public sealed class CommanderChangeTests
{
    [Fact]
    public async Task ChoosingAnotherCommanderReplacesItAndKeepsTheCards()
    {
        var harness = new UiHarness();
        var viewModel = await UiHarness.WithCommanderAsync(harness, Cards.Brago);
        var deck = harness.Session.Deck!;
        deck.AddCard("sol-ring", "sol-ring-print", DeckZone.Mainboard);

        await ChooseCommanderAsync(harness, viewModel, Cards.Krenko);

        Assert.Same(deck, harness.Session.Deck);
        Assert.Equal("Krenko, Mob Boss", deck.PrimaryCommander.Name);
        Assert.Single(deck.Entries);
    }

    [Fact]
    public async Task ChangingTheCommanderSwitchesTheThemeToTheNewIdentity()
    {
        var harness = new UiHarness();
        var viewModel = await UiHarness.WithCommanderAsync(harness, Cards.Brago);

        await ChooseCommanderAsync(harness, viewModel, Cards.Korvold);

        Assert.Equal(ColorIdentity.Parse("B,R,G"), harness.Theme.Applied[^1]);
        Assert.Equal(ColorIdentity.Parse("B,R,G"), harness.Session.Deck!.EffectiveColorIdentity);
    }

    [Fact]
    public async Task ChangingTheCommanderUpdatesTheHeader()
    {
        var harness = new UiHarness();
        var viewModel = await UiHarness.WithCommanderAsync(harness, Cards.Brago);
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        await ChooseCommanderAsync(harness, viewModel, Cards.Korvold);

        Assert.Equal("Korvold, Fae-Cursed King", viewModel.HeaderTitle);
        Assert.Equal("Jund", viewModel.IdentityName);
        Assert.Contains(nameof(viewModel.HeaderTitle), changed);
        Assert.Contains(nameof(viewModel.IdentityName), changed);
    }

    [Fact]
    public async Task OffColorCardsAreFlaggedAfterTheCommanderChanges()
    {
        var harness = new UiHarness();
        var viewModel = await UiHarness.WithCommanderAsync(harness, Cards.Brago);
        var deck = harness.Session.Deck!;
        deck.AddCard("counterspell", "counterspell-print", DeckZone.Mainboard,
            oracleCard: new OracleCard("Counterspell", "Instant", ColorIdentity.Parse("U")));

        await ChooseCommanderAsync(harness, viewModel, Cards.Krenko);

        Assert.True(Assert.Single(deck.Entries).HasColorIdentityViolation);
    }

    internal static async Task ChooseCommanderAsync(UiHarness harness, UI.MainWindowViewModel viewModel, CardSearchResult commander)
    {
        harness.Search.Catalog.Add(commander);
        viewModel.PrimaryCommander.Query = commander.Name;
        await viewModel.PrimaryCommander.SearchCommand.ExecuteAsync(null);
        viewModel.PrimaryCommander.SelectCommand.Execute(viewModel.PrimaryCommander.Results.Single(result => result == commander));
    }
}
