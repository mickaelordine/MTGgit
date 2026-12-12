using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The Home browses folders like a file explorer: sub-folders, breadcrumb, up; decks move between folders.
public sealed class DeckFoldersTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly DeckCommander Krenko = new("Krenko, Mob Boss", ColorIdentity.Parse("R"));

    [Fact]
    public async Task AFolderCreatedInsideAnotherIsReachedThroughItAndTheBreadcrumb()
    {
        var (harness, home) = await HomeWithAsync("Krenko");
        harness.Dialogs.OnAskText = (_, _) => "cEDH";
        await home.NewFolderCommand.ExecuteAsync(null);
        await home.OpenFolderCommand.ExecuteAsync(Folder(home, "cEDH"));
        harness.Dialogs.OnAskText = (_, _) => "  Turbo ";

        await home.NewFolderCommand.ExecuteAsync(null);

        Assert.Equal(["Turbo"], home.Folders.Select(folder => folder.Name));
        Assert.Empty(home.Decks);
        Assert.Equal([FolderTree.RootName, "cEDH"], home.Breadcrumb.Select(step => step.Name));
        await home.OpenFolderCommand.ExecuteAsync(home.Breadcrumb[0]);
        Assert.Equal(["cEDH"], home.Folders.Select(folder => folder.Name));
        Assert.Equal(["Krenko"], home.Decks.Select(deck => deck.Name));
    }

    [Fact]
    public async Task UpGoesToTheParentFolder()
    {
        var (harness, home) = await HomeWithAsync();
        var cedh = await CreateFolderAsync(harness, home, "cEDH");
        await home.OpenFolderCommand.ExecuteAsync(cedh);
        await CreateFolderAsync(harness, home, "Turbo");
        await home.OpenFolderCommand.ExecuteAsync(Folder(home, "Turbo"));

        await home.UpCommand.ExecuteAsync(null);

        Assert.Equal("cEDH", home.Breadcrumb[^1].Name);
        Assert.True(home.CanGoUp);
        await home.UpCommand.ExecuteAsync(null);
        Assert.False(home.CanGoUp);
    }

    [Fact]
    public async Task ADeckMovedIntoAFolderIsListedThereOnly()
    {
        var (harness, home) = await HomeWithAsync("Krenko", "Yuriko");
        await CreateFolderAsync(harness, home, "cEDH");
        harness.Dialogs.OnChooseFolder = (_, choices) => choices.Single(choice => choice.Path == "cEDH");

        await home.MoveDeckCommand.ExecuteAsync(Deck(home, "Yuriko"));

        Assert.Equal(["Krenko"], home.Decks.Select(deck => deck.Name));
        await home.OpenFolderCommand.ExecuteAsync(Folder(home, "cEDH"));
        Assert.Equal(["Yuriko"], home.Decks.Select(deck => deck.Name));
    }

    [Fact]
    public async Task TheMoveChoicesAreTheRootAndEveryFolderByPath()
    {
        var (harness, home) = await HomeWithAsync("Krenko");
        var cedh = await CreateFolderAsync(harness, home, "cEDH");
        await home.OpenFolderCommand.ExecuteAsync(cedh);
        await CreateFolderAsync(harness, home, "Turbo");
        await home.UpCommand.ExecuteAsync(null);
        IReadOnlyList<FolderChoice>? offered = null;
        harness.Dialogs.OnChooseFolder = (_, choices) => { offered = choices; return null; };

        await home.MoveDeckCommand.ExecuteAsync(Deck(home, "Krenko"));

        Assert.Equal([FolderTree.RootName, "cEDH", "cEDH / Turbo"], offered!.Select(choice => choice.Path));
        Assert.Equal(["Krenko"], home.Decks.Select(deck => deck.Name));
    }

    [Fact]
    public async Task DeletingAFolderBringsItsContentUpOneLevel()
    {
        var (harness, home) = await HomeWithAsync("Krenko");
        var cedh = await CreateFolderAsync(harness, home, "cEDH");
        harness.Dialogs.OnChooseFolder = (_, choices) => choices.Single(choice => choice.Path == "cEDH");
        await home.MoveDeckCommand.ExecuteAsync(Deck(home, "Krenko"));
        await home.OpenFolderCommand.ExecuteAsync(cedh);
        await CreateFolderAsync(harness, home, "Turbo");
        await home.UpCommand.ExecuteAsync(null);

        await home.DeleteFolderCommand.ExecuteAsync(Folder(home, "cEDH"));

        Assert.Equal(["Turbo"], home.Folders.Select(folder => folder.Name));
        Assert.Equal(["Krenko"], home.Decks.Select(deck => deck.Name));
    }

    [Fact]
    public async Task AFolderIsRenamedAndABlankNameIsRefused()
    {
        var (harness, home) = await HomeWithAsync();
        await CreateFolderAsync(harness, home, "cEDH");
        harness.Dialogs.OnAskText = (_, initial) => initial == "cEDH" ? "Competitive" : null;

        await home.RenameFolderCommand.ExecuteAsync(Folder(home, "cEDH"));
        Assert.Equal(["Competitive"], home.Folders.Select(folder => folder.Name));

        harness.Dialogs.OnAskText = (_, _) => "   ";
        await home.RenameFolderCommand.ExecuteAsync(Folder(home, "Competitive"));

        Assert.Equal(["Competitive"], home.Folders.Select(folder => folder.Name));
        Assert.Equal("A folder needs a name.", home.ErrorMessage);
    }

    [Fact]
    public async Task CancellingTheNameDialogCreatesNothing()
    {
        var (harness, home) = await HomeWithAsync();
        harness.Dialogs.OnAskText = (_, _) => null;

        await home.NewFolderCommand.ExecuteAsync(null);

        Assert.Empty(home.Folders);
        Assert.Null(home.ErrorMessage);
    }

    [Fact]
    public async Task AFolderCannotMoveIntoItsOwnSubFolder()
    {
        var (harness, home) = await HomeWithAsync();
        var cedh = await CreateFolderAsync(harness, home, "cEDH");
        await home.OpenFolderCommand.ExecuteAsync(cedh);
        await CreateFolderAsync(harness, home, "Turbo");
        await home.UpCommand.ExecuteAsync(null);
        harness.Dialogs.OnChooseFolder = (_, choices) => choices.Single(choice => choice.Path == "cEDH / Turbo");

        await home.MoveFolderCommand.ExecuteAsync(Folder(home, "cEDH"));

        Assert.Equal(["cEDH"], home.Folders.Select(folder => folder.Name));
        Assert.Equal("cEDH cannot move into itself or one of its sub-folders.", home.ErrorMessage);
    }

    [Fact]
    public async Task InsideAFolderFavoritesComeFirstAndThePanelShowsEveryFavorite()
    {
        var (harness, home) = await HomeWithAsync("Atraxa", "Krenko", "Yuriko");
        await CreateFolderAsync(harness, home, "cEDH");
        harness.Dialogs.OnChooseFolder = (_, choices) => choices.Single(choice => choice.Path == "cEDH");
        await home.MoveDeckCommand.ExecuteAsync(Deck(home, "Atraxa"));
        await home.MoveDeckCommand.ExecuteAsync(Deck(home, "Yuriko"));
        await home.ToggleFavoriteCommand.ExecuteAsync(Deck(home, "Krenko"));

        await home.OpenFolderCommand.ExecuteAsync(Folder(home, "cEDH"));
        await home.ToggleFavoriteCommand.ExecuteAsync(Deck(home, "Yuriko"));

        Assert.Equal(["Yuriko", "Atraxa"], home.Decks.Select(deck => deck.Name));
        Assert.Equal(["Krenko", "Yuriko"], home.Favorites.Select(deck => deck.Name));
    }

    [Fact]
    public void TheHomeShowsTheBreadcrumbFoldersAndTheirActions()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/HomeView.xaml"));

        var sources = view.Descendants(Presentation + "ItemsControl").Select(items => (string?)items.Attribute("ItemsSource")).ToArray();
        Assert.Contains("{Binding Breadcrumb}", sources);
        Assert.Contains("{Binding Folders}", sources);
        var commands = view.Descendants().Select(element => (string?)element.Attribute("Command")).OfType<string>().ToArray();
        foreach (var command in new[] { "UpCommand", "NewFolderCommand", "OpenFolderCommand", "RenameFolderCommand", "MoveFolderCommand", "DeleteFolderCommand", "MoveDeckCommand" })
        {
            Assert.Contains(commands, binding => binding.Contains(command));
        }
    }

    [Fact]
    public async Task ADeckDroppedOnAFolderMovesIntoIt()
    {
        var (harness, home) = await HomeWithAsync("Krenko", "Yuriko");
        var cedh = await CreateFolderAsync(harness, home, "cEDH");

        Assert.True(home.CanDropDeck(Deck(home, "Yuriko"), cedh));
        await home.DropDeckAsync(Deck(home, "Yuriko"), cedh);

        Assert.Equal(["Krenko"], home.Decks.Select(deck => deck.Name));
        await home.OpenFolderCommand.ExecuteAsync(cedh);
        Assert.Equal(["Yuriko"], home.Decks.Select(deck => deck.Name));
    }

    [Fact]
    public async Task ADeckDroppedOnABreadcrumbStepMovesThere()
    {
        var (harness, home) = await HomeWithAsync("Krenko");
        var cedh = await CreateFolderAsync(harness, home, "cEDH");
        await home.DropDeckAsync(Deck(home, "Krenko"), cedh);
        await home.OpenFolderCommand.ExecuteAsync(cedh);
        var root = home.Breadcrumb[0];

        await home.DropDeckAsync(Deck(home, "Krenko"), root);

        Assert.Empty(home.Decks);
        await home.UpCommand.ExecuteAsync(null);
        Assert.Equal(["Krenko"], home.Decks.Select(deck => deck.Name));
    }

    [Fact]
    public async Task DroppingADeckOnTheFolderItIsAlreadyInDoesNothing()
    {
        var (harness, home) = await HomeWithAsync("Krenko");
        var root = home.Breadcrumb[0];

        Assert.False(home.CanDropDeck(Deck(home, "Krenko"), root));
        Assert.False(home.CanDropDeck(null, root));
        await home.DropDeckAsync(Deck(home, "Krenko"), root);

        Assert.Equal(["Krenko"], home.Decks.Select(deck => deck.Name));
        Assert.Null(home.ErrorMessage);
    }

    [Fact]
    public void DeckRowsCanBeDraggedOntoFolderRowsAndBreadcrumbSteps()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/HomeView.xaml"));
        var buttons = view.Descendants(Presentation + "Button").ToArray();

        var deckRow = Assert.Single(buttons, button => (string?)button.Attribute("Command") == "{Binding DataContext.OpenCommand, RelativeSource={RelativeSource AncestorType=local:HomeView}}"
            && button.Attribute("PreviewMouseLeftButtonDown") is not null);
        Assert.Equal("DeckRow_PreviewMouseLeftButtonDown", (string?)deckRow.Attribute("PreviewMouseLeftButtonDown"));
        Assert.Equal("DeckRow_MouseMove", (string?)deckRow.Attribute("MouseMove"));
        var targets = buttons.Where(button => (string?)button.Attribute("Drop") == "Folder_Drop").ToArray();
        Assert.Equal(2, targets.Length);
        Assert.All(targets, target =>
        {
            Assert.Equal("True", (string?)target.Attribute("AllowDrop"));
            Assert.Equal("Folder_DragOver", (string?)target.Attribute("DragOver"));
        });
    }

    private static DeckListItem Deck(HomeViewModel home, string name) => home.Decks.Single(deck => deck.Name == name);

    private static FolderListItem Folder(HomeViewModel home, string name) => home.Folders.Single(folder => folder.Name == name);

    private static async Task<FolderListItem> CreateFolderAsync(UiHarness harness, HomeViewModel home, string name)
    {
        harness.Dialogs.OnAskText = (_, _) => name;
        await home.NewFolderCommand.ExecuteAsync(null);
        return Folder(home, name);
    }

    private static async Task<(UiHarness Harness, HomeViewModel Home)> HomeWithAsync(params string[] names)
    {
        var harness = new UiHarness();
        foreach (var name in names)
        {
            await harness.Decks.SaveAsync(Guid.NewGuid(), name, Core.Deck.Create(Krenko));
        }

        var shell = harness.CreateShell();
        await shell.Home.Loading;
        return (harness, shell.Home);
    }
}
