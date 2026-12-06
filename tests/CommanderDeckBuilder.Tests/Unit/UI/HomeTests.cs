using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;
using Microsoft.Extensions.DependencyInjection;

namespace CommanderDeckBuilder.Tests;

public sealed class HomeTests
{
    private static readonly DeckCommander Tymna = new("Tymna the Weaver", ColorIdentity.Parse("W,B"));
    private static readonly DeckCommander Kraum = new("Kraum, Ludevic's Opus", ColorIdentity.Parse("U,R"), DeckCommanderMechanic.Partner);
    private static readonly DeckCommander Krenko = new("Krenko, Mob Boss", ColorIdentity.Parse("R"));

    [Fact]
    public async Task TheAppStartsOnTheHomeListingEveryDeckByName()
    {
        var harness = new UiHarness();
        await harness.Decks.SaveAsync(Guid.NewGuid(), "Zeta goblins", Deck.Create(Krenko));
        await harness.Decks.SaveAsync(Guid.NewGuid(), "Alpha partners", Deck.Create(Tymna, Kraum));

        var shell = harness.CreateShell();
        await shell.Home.Loading;

        Assert.Same(shell.Home, shell.CurrentPage);
        Assert.Equal(["Alpha partners", "Zeta goblins"], shell.Home.Decks.Select(deck => deck.Name));
        var partners = shell.Home.Decks[0];
        Assert.Equal("Tymna the Weaver + Kraum, Ludevic's Opus", partners.Commanders);
        Assert.Equal("Yore", partners.IdentityName);
        Assert.Equal(['W', 'U', 'B', 'R'], partners.Colors);
    }

    [Fact]
    public async Task OpeningADeckShowsItInTheBuilderWithItsTheme()
    {
        var harness = new UiHarness();
        var id = Guid.NewGuid();
        var deck = Deck.Create(Krenko);
        deck.AddCard("card", "printing", DeckZone.Mainboard);
        await harness.Decks.SaveAsync(id, "Goblins", deck);
        var shell = harness.CreateShell();
        await shell.Home.Loading;

        await shell.Home.OpenCommand.ExecuteAsync(shell.Home.Decks.Single());

        Assert.Same(shell.Builder, shell.CurrentPage);
        Assert.Equal(id, harness.Session.DeckId);
        Assert.Equal("Goblins", harness.Session.DeckName);
        Assert.Single(harness.Session.Deck!.Entries);
        Assert.Equal(ColorIdentity.Parse("R"), harness.Theme.Applied[^1]);
        Assert.Equal("Goblins", shell.Builder.DeckName);
    }

    [Fact]
    public async Task OpeningADeckDoesNotSaveIt()
    {
        var harness = new UiHarness();
        await harness.Decks.SaveAsync(Guid.NewGuid(), "Goblins", Deck.Create(Krenko));
        var shell = harness.CreateShell();
        await shell.Home.Loading;
        harness.Decks.Fails = true;

        await shell.Home.OpenCommand.ExecuteAsync(shell.Home.Decks.Single());
        await harness.Session.PendingSave;

        Assert.Null(harness.Session.SaveError);
    }

    [Fact]
    public async Task GoingBackClosesTheDeckAndRefreshesTheList()
    {
        var harness = new UiHarness();
        var shell = harness.CreateShell();
        await shell.Home.Loading;
        await harness.Session.CreateDeckAsync(Cards.Atraxa.Name, Cards.Atraxa, null);
        await harness.Session.PendingSave;

        shell.Builder.BackToDecksCommand.Execute(null);
        await shell.Home.Loading;

        Assert.Same(shell.Home, shell.CurrentPage);
        Assert.Null(harness.Session.Deck);
        Assert.Equal(ColorIdentity.Parse(""), harness.Theme.Applied[^1]);
        Assert.Equal([Cards.Atraxa.Name], shell.Home.Decks.Select(deck => deck.Name));
    }

    [Fact]
    public async Task ALibraryThatCannotBeReadIsReportedOnTheHome()
    {
        var harness = new UiHarness();
        harness.Decks.ListFails = true;

        var shell = harness.CreateShell();
        await shell.Home.Loading;

        Assert.Equal("The deck library could not be read: no such column: FolderId", shell.Home.ErrorMessage);
        Assert.Empty(shell.Home.Decks);
    }

    [Fact]
    public async Task TheLibraryIsReadOnlyWhenTheShellStarts()
    {
        var harness = new UiHarness();
        await harness.Decks.SaveAsync(Guid.NewGuid(), "Goblins", Deck.Create(Krenko));

        var shell = harness.CreateShell(start: false);
        Assert.Same(shell.Home, shell.CurrentPage);
        Assert.Empty(shell.Home.Decks);

        shell.Start();
        await shell.Home.Loading;

        Assert.Single(shell.Home.Decks);
    }

    [Fact]
    public async Task ADeckThatNoLongerExistsIsReportedInsteadOfOpened()
    {
        var harness = new UiHarness();
        var id = Guid.NewGuid();
        await harness.Decks.SaveAsync(id, "Goblins", Deck.Create(Krenko));
        var shell = harness.CreateShell();
        await shell.Home.Loading;
        harness.Decks.Saved.Remove(id);

        await shell.Home.OpenCommand.ExecuteAsync(shell.Home.Decks.Single());

        Assert.Same(shell.Home, shell.CurrentPage);
        Assert.Equal("Goblins no longer exists.", shell.Home.ErrorMessage);
    }

    [Fact]
    public async Task ADeckThatCannotBeReadIsReportedInsteadOfCrashing()
    {
        var harness = new UiHarness();
        await harness.Decks.SaveAsync(Guid.NewGuid(), "Goblins", Deck.Create(Krenko));
        var shell = harness.CreateShell();
        await shell.Home.Loading;
        harness.Decks.LoadFails = true;

        await shell.Home.OpenCommand.ExecuteAsync(shell.Home.Decks.Single());

        Assert.Same(shell.Home, shell.CurrentPage);
        Assert.Equal("Goblins could not be opened: database is locked", shell.Home.ErrorMessage);
    }

    [Fact]
    public void EachIdentityColorIsShownAsAManaPip()
    {
        Sta.Run(() =>
        {
            var converter = new ManaColorBrushConverter();

            var brush = (System.Windows.Media.SolidColorBrush)converter.Convert('U', typeof(System.Windows.Media.Brush), null!, System.Globalization.CultureInfo.InvariantCulture);

            Assert.Equal(IdentityPalette.ManaColor('U'), brush.Color);
            var home = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/HomeView.xaml"));
            Assert.Contains(home.Descendants(), element => (string?)element.Attribute("ItemsSource") == "{Binding Colors}");
        });
    }

    [Fact]
    public void TheWindowShowsTheCurrentPageWithOneViewPerPage()
    {
        var window = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/MainWindow.xaml"));

        Assert.Contains(window.Descendants(), element => element.Name.LocalName == "ContentControl"
            && (string?)element.Attribute("Content") == "{Binding CurrentPage}");
        var templates = window.Descendants().Where(element => element.Name.LocalName == "DataTemplate")
            .Select(element => (string?)element.Attribute("DataType")).ToArray();
        Assert.Contains("{x:Type local:HomeViewModel}", templates);
        Assert.Contains("{x:Type local:MainWindowViewModel}", templates);
    }

    [Fact]
    public void TheWindowIsBoundToTheShell()
    {
        Sta.Run(() =>
        {
            using var provider = AppHost.CreateServiceProvider();

            Assert.IsType<ShellViewModel>(provider.GetRequiredService<MainWindow>().DataContext);
        });
    }
}
