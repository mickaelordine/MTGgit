using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief A star makes a deck a favorite: it goes on top of the list and into the ranked "Favorite decks" panel (1 to 5).
public sealed class FavoriteDecksTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly DeckCommander Krenko = new("Krenko, Mob Boss", ColorIdentity.Parse("R"));

    [Fact]
    public async Task AStarredDeckGoesOnTopOfTheListAndFirstInTheFavorites()
    {
        var (_, home) = await HomeWithAsync("Atraxa", "Krenko", "Yuriko");

        await home.ToggleFavoriteCommand.ExecuteAsync(Item(home, "Yuriko"));

        Assert.Equal(["Yuriko", "Atraxa", "Krenko"], home.Decks.Select(deck => deck.Name));
        var favorite = Assert.Single(home.Favorites);
        Assert.Equal(("Yuriko", 1), (favorite.Name, favorite.FavoriteRank));
        Assert.True(Item(home, "Yuriko").IsFavorite);
    }

    [Fact]
    public async Task FavoritesAreRankedInStarOrderAndReorderedWithTheArrows()
    {
        var (harness, home) = await HomeWithAsync("Atraxa", "Krenko");
        await home.ToggleFavoriteCommand.ExecuteAsync(Item(home, "Atraxa"));
        await home.ToggleFavoriteCommand.ExecuteAsync(Item(home, "Krenko"));
        Assert.Equal(["Atraxa", "Krenko"], home.Favorites.Select(deck => deck.Name));

        await home.MoveFavoriteUpCommand.ExecuteAsync(Item(home, "Krenko"));

        Assert.Equal(["Krenko", "Atraxa"], home.Favorites.Select(deck => deck.Name));
        Assert.Equal(["Krenko", "Atraxa"], home.Decks.Select(deck => deck.Name));
        Assert.Equal([1, 2], home.Favorites.Select(deck => deck.FavoriteRank!.Value));

        await home.MoveFavoriteDownCommand.ExecuteAsync(Item(home, "Krenko"));

        Assert.Equal(["Atraxa", "Krenko"], harness.Decks.Favorites.Decks.Select(id => harness.Decks.Saved[id].Name));
    }

    [Fact]
    public async Task ASixthStarIsRefusedWithAMessage()
    {
        var (_, home) = await HomeWithAsync("A", "B", "C", "D", "E", "F");
        foreach (var name in new[] { "A", "B", "C", "D", "E" })
        {
            await home.ToggleFavoriteCommand.ExecuteAsync(Item(home, name));
        }

        await home.ToggleFavoriteCommand.ExecuteAsync(Item(home, "F"));

        Assert.Equal(5, home.Favorites.Count);
        Assert.False(Item(home, "F").IsFavorite);
        Assert.Equal("Only 5 decks can be favorites: remove a star first.", home.ErrorMessage);
    }

    [Fact]
    public async Task RemovingAStarCompactsTheRanks()
    {
        var (_, home) = await HomeWithAsync("Atraxa", "Krenko", "Yuriko");
        foreach (var name in new[] { "Atraxa", "Krenko", "Yuriko" })
        {
            await home.ToggleFavoriteCommand.ExecuteAsync(Item(home, name));
        }

        await home.ToggleFavoriteCommand.ExecuteAsync(Item(home, "Atraxa"));

        Assert.Equal([("Krenko", 1), ("Yuriko", 2)], home.Favorites.Select(deck => (deck.Name, deck.FavoriteRank!.Value)));
        Assert.False(Item(home, "Atraxa").IsFavorite);
    }

    [Fact]
    public async Task AFavoriteThatCannotBeSavedIsReported()
    {
        var (harness, home) = await HomeWithAsync("Atraxa");
        harness.Decks.Fails = true;

        await home.ToggleFavoriteCommand.ExecuteAsync(Item(home, "Atraxa"));

        Assert.Equal("The favorites could not be saved: disk full", home.ErrorMessage);
        Assert.Empty(home.Favorites);
    }

    [Fact]
    public void EveryRowHasAStarAndTheFavoritesPanelHasArrows()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/HomeView.xaml"));

        Assert.Contains(view.Descendants(), element => ((string?)element.Attribute("Command"))?.Contains("ToggleFavoriteCommand") == true);
        var favorites = view.Descendants(Presentation + "ItemsControl").Single(items => (string?)items.Attribute("ItemsSource") == "{Binding Favorites}");
        var commands = favorites.Descendants(Presentation + "Button").Select(button => (string?)button.Attribute("Command")).ToArray();
        Assert.Contains(commands, command => command?.Contains("MoveFavoriteUpCommand") == true);
        Assert.Contains(commands, command => command?.Contains("MoveFavoriteDownCommand") == true);
        Assert.Contains(favorites.Descendants(Presentation + "TextBlock"), text => (string?)text.Attribute("Text") == "{Binding FavoriteRank}");
    }

    private static DeckListItem Item(HomeViewModel home, string name) => home.Decks.Single(deck => deck.Name == name);

    private static async Task<(UiHarness Harness, HomeViewModel Home)> HomeWithAsync(params string[] names)
    {
        var harness = new UiHarness();
        foreach (var name in names)
        {
            await harness.Decks.SaveAsync(Guid.NewGuid(), name, Deck.Create(Krenko));
        }

        var shell = harness.CreateShell();
        await shell.Home.Loading;
        return (harness, shell.Home);
    }
}
