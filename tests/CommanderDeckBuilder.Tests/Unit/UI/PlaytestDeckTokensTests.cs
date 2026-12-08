using System.IO;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Creating the tokens the deck can make, from the catalog (#21 feedback, slice 10b).
public sealed class PlaytestDeckTokensTests
{
    private static readonly DeckToken Goblin = new("Goblin", "Token Creature — Goblin", "1/1", "0f6b3b7e-8c0e-4c55-9b7a-3d2d7a6c0001", "https://cards.example.test/goblin.jpg");

    // Suite: deck tokens on the table
    [Fact]
    public async Task TheTableListsTheTokensTheDeckCanMake()
    {
        var (harness, table) = await TableWithTokensAsync();

        Assert.Equal([Goblin], table.DeckTokens);
        Assert.Contains(Cards.Krenko.OracleId, harness.Tokens.AskedFor);
    }

    // Suite: loading the tokens safely (review of slice 10)
    [Fact]
    public async Task ALateTokenLoadOfAnEarlierGameIsIgnored()
    {
        var (harness, shell) = await PlaytestTableTests.ShellWithDeckAsync();
        harness.Tokens.Add(Cards.Krenko.OracleId, Goblin);
        var hold = harness.Tokens.HoldNext();
        shell.Builder.PlaytestCommand.Execute(null);
        var table = (PlaytestViewModel)shell.CurrentPage!;
        var earlier = table.TokensLoaded;
        table.SelectedDeckToken = Goblin;

        harness.Tokens.Clear();
        table.Start(harness.Session.Deck!);
        hold.SetResult();
        await earlier;

        Assert.Empty(table.DeckTokens);
        Assert.Null(table.SelectedDeckToken);
    }

    [Fact]
    public async Task ACatalogFailureLeavesNoDeckTokens()
    {
        var (harness, shell) = await PlaytestTableTests.ShellWithDeckAsync();
        harness.Tokens.Fails = true;

        shell.Builder.PlaytestCommand.Execute(null);
        var table = (PlaytestViewModel)shell.CurrentPage!;
        await table.TokensLoaded;

        Assert.Empty(table.DeckTokens);
    }

    [Fact]
    public async Task ATokenWhosePictureCannotBeFetchedShowsItsName()
    {
        var (harness, table) = await TableWithTokensAsync();
        harness.ImageCache.Fails = true;
        table.SelectedDeckToken = Goblin;

        table.CreateDeckTokenCommand.Execute(null);
        await table.ImagesLoaded;

        Assert.Null(table.Battlefield.Single().ImagePath);
    }

    [Fact]
    public async Task CreatingADeckTokenNeedsAChosenToken()
    {
        var (_, table) = await TableWithTokensAsync();
        Assert.False(table.CreateDeckTokenCommand.CanExecute(null));

        table.SelectedDeckToken = Goblin;

        Assert.True(table.CreateDeckTokenCommand.CanExecute(null));
    }

    private static async Task<(UiHarness Harness, PlaytestViewModel Table)> TableWithTokensAsync()
    {
        var (harness, shell) = await PlaytestTableTests.ShellWithDeckAsync();
        harness.Tokens.Add(Cards.Krenko.OracleId, Goblin);
        shell.Builder.PlaytestCommand.Execute(null);
        var table = (PlaytestViewModel)shell.CurrentPage!;
        await table.TokensLoaded;
        table.KeepCommand.Execute(null);
        return (harness, table);
    }

    [Fact]
    public async Task CreatingADeckTokenPutsItsCopiesOnTheBattlefieldWithItsPicture()
    {
        var (_, table) = await TableWithTokensAsync();
        table.SelectedDeckToken = Goblin;
        table.TokenQuantity = 2;

        table.CreateDeckTokenCommand.Execute(null);
        await table.ImagesLoaded;

        Assert.Equal(2, table.Battlefield.Count(card => card.Card.IsToken && card.Card.Card.TypeLine == Goblin.TypeLine));
        Assert.All(table.Battlefield, card => Assert.Equal(FakeImageCacheService.PathFor(Guid.Parse(Goblin.ScryfallId)), card.ImagePath));
    }

    // Suite: the view
    [Fact]
    public void TheTokenPanelOffersTheDeckTokens()
    {
        var view = File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/PlaytestView.xaml"));

        Assert.Contains("ItemsSource=\"{Binding DeckTokens}\"", view);
        Assert.Contains("{Binding CreateDeckTokenCommand}", view);
    }

    // Suite: only the deck's tokens (feedback round 2, slice 14)
    [Fact]
    public void NoTypedTokenCanBeCreated()
    {
        var view = File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/PlaytestView.xaml"));

        Assert.DoesNotContain("CreateTokenCommand", view);
        Assert.DoesNotContain("TokenName", view);
        Assert.Null(typeof(PlaytestViewModel).GetProperty("TokenName"));
        Assert.Null(typeof(PlaytestViewModel).GetProperty("CreateTokenCommand"));
    }
}
