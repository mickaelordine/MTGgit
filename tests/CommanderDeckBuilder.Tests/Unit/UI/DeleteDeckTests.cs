using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief A deck can be deleted from the Home, after a confirmation (round 4, R4).
public sealed class DeleteDeckTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly DeckCommander Krenko = new("Krenko, Mob Boss", ColorIdentity.Parse("R"));

    [Fact]
    public async Task AConfirmedDeleteRemovesTheDeckFromTheLibrary()
    {
        var (harness, home) = await HomeWithAsync("Krenko", "Yuriko");
        string? warning = null;
        harness.Dialogs.OnConfirm = (_, message) => { warning = message; return true; };

        await home.DeleteDeckCommand.ExecuteAsync(home.Decks.Single(deck => deck.Name == "Yuriko"));

        Assert.Equal("Delete \"Yuriko\"? Its cards and its whole history will be lost. This cannot be undone.", warning);
        Assert.Equal(["Krenko"], home.Decks.Select(deck => deck.Name));
        Assert.Single(harness.Decks.Saved);
    }

    [Fact]
    public async Task ARefusedDeleteKeepsTheDeck()
    {
        var (harness, home) = await HomeWithAsync("Krenko");

        await home.DeleteDeckCommand.ExecuteAsync(home.Decks.Single());

        Assert.Single(home.Decks);
        Assert.Single(harness.Decks.Saved);
    }

    [Fact]
    public void TheDeckMenuOffersDelete()
    {
        var home = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/HomeView.xaml"));

        Assert.Contains(home.Descendants(Presentation + "MenuItem"), item =>
            (string?)item.Attribute("Header") == "Delete…" && (string?)item.Attribute("Command") == "{Binding DeleteDeckCommand}");
    }

    [Fact]
    public async Task DeletingInSqliteRemovesTheDeckItsCardsAndItsHistory()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var decks = new SqliteDeckRepository(fixture.Paths);
        var history = new SqliteDeckHistoryStore(fixture.Paths);
        var keep = Guid.NewGuid();
        var gone = Guid.NewGuid();
        var deck = Deck.Create(Krenko);
        deck.AddCard("00000000-0000-0000-0000-00000000000a", "10000000-0000-0000-0000-00000000000a", DeckZone.Mainboard);
        await decks.SaveAsync(keep, "Keep", deck);
        await decks.SaveAsync(gone, "Gone", deck);
        var snapshot = DeckSnapshot.Of(deck);
        await history.AppendAsync(new DeckCommit("aaaaaaaa", keep, null, "main", "Initial deck creation", DateTimeOffset.UnixEpoch, snapshot));
        await history.AppendAsync(new DeckCommit("bbbbbbbb", gone, null, "main", "Initial deck creation", DateTimeOffset.UnixEpoch, snapshot));

        await decks.DeleteDeckAsync(gone);

        Assert.Null(await decks.LoadAsync(gone));
        Assert.Null(await history.GetHeadAsync(gone));
        Assert.Equal(["Keep"], (await decks.ListAsync()).Select(summary => summary.Name));
        Assert.NotNull(await history.GetHeadAsync(keep));
        Assert.NotNull(await decks.LoadAsync(keep));
    }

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
