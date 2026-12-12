using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The side tab bar of the Home (Decks, Hidden Gems) and the Hidden Gems page (round 9, R8).
public sealed class HiddenGemsTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardSearchResult Bond = Cards.Card("Sanguine Bond", "B", "Enchantment");
    private static readonly CardSearchResult Tithe = Cards.Card("Smothering Tithe", "W", "Enchantment");

    [Fact]
    public async Task EveryGemIsListedByCategoryWithItsNoteAndPicture()
    {
        var harness = Harness();
        var gems = harness.CreateHiddenGems();

        await gems.LoadAsync();

        Assert.Equal(["Sanguine Bond", "Smothering Tithe", "Unknown Card"], gems.Gems.Select(gem => gem.CardName));
        var bond = gems.Gems[0];
        Assert.Equal(("Drain", "Lifegain becomes a kill."), (bond.Category, bond.Note));
        Assert.Equal(FakeImageCacheService.PathFor(Cards.GuidFor("Sanguine Bond|M10|87")), bond.ImagePath);
        Assert.Null(gems.Gems[2].ImagePath);
        Assert.False(gems.IsEmpty);
    }

    [Fact]
    public async Task ACategoryChipShowsOnlyItsGemsAndAllShowsThemAgain()
    {
        var gems = Harness().CreateHiddenGems();
        await gems.LoadAsync();

        Assert.Equal(["All (3)", "Win condition (0)", "Drain (1)", "Ramp (2)"], gems.Categories.Select(chip => chip.Label));

        gems.SelectCategoryCommand.Execute(gems.Categories[3]);
        Assert.Equal(["Smothering Tithe", "Unknown Card"], gems.Gems.Select(gem => gem.CardName));
        Assert.Same(gems.Categories[3], gems.SelectedCategory);
        Assert.Equal([false, false, false, true], gems.Categories.Select(chip => chip.IsSelected));

        gems.SelectCategoryCommand.Execute(gems.Categories[0]);
        Assert.Equal(3, gems.Gems.Count);
    }

    [Fact]
    public async Task WithoutGemsThePageSaysSo()
    {
        var harness = new UiHarness();
        var gems = harness.CreateHiddenGems();

        await gems.LoadAsync();

        Assert.True(gems.IsEmpty);
        Assert.Empty(gems.Gems);
    }

    [Fact]
    public async Task AnUnreadableListIsReportedNotThrown()
    {
        var harness = new UiHarness();
        harness.HiddenGemSource.Failure = new FormatException("The hidden gems list is not valid JSON: oops");
        var gems = harness.CreateHiddenGems();

        await gems.LoadAsync();

        Assert.Equal("The hidden gems list is not valid JSON: oops", gems.ErrorMessage);
    }

    [Fact]
    public async Task TheSideBarSwitchesBetweenDecksAndHiddenGems()
    {
        var harness = Harness();
        var shell = harness.CreateShell();

        Assert.True(shell.IsSideBarShown);
        Assert.True(shell.IsDecksPageShown);

        await shell.ShowHiddenGemsCommand.ExecuteAsync(null);
        Assert.Same(shell.HiddenGems, shell.CurrentPage);
        Assert.True(shell.IsSideBarShown);
        Assert.True(shell.IsHiddenGemsPageShown);
        Assert.Equal(3, shell.HiddenGems.Gems.Count);

        shell.ShowDecksCommand.Execute(null);
        Assert.Same(shell.Home, shell.CurrentPage);
    }

    [Fact]
    public async Task TheSideBarIsHiddenInTheDeckBuilder()
    {
        var harness = Harness();
        await harness.Decks.SaveAsync(Guid.NewGuid(), "Krenko", Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R"))));
        var shell = harness.CreateShell();
        await shell.Home.Loading;

        await shell.Home.OpenCommand.ExecuteAsync(shell.Home.Decks.Single());

        Assert.False(shell.IsSideBarShown);
    }

    [Fact]
    public void TheSideBarExpandsOnClickOfItsToggle()
    {
        var shell = Harness().CreateShell();

        Assert.False(shell.IsSideBarExpanded);
        shell.ToggleSideBarCommand.Execute(null);
        Assert.True(shell.IsSideBarExpanded);
    }

    [Fact]
    public void TheWindowHasASideBarThatWidensOnHoverOrWhenExpanded()
    {
        var window = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/MainWindow.xaml"));
        var bar = Assert.Single(window.Descendants(Presentation + "Border"),
            border => border.Attributes().Any(attribute => attribute.Name.LocalName == "Name" && attribute.Value == "SideBar"));

        // Over the page on the left: hovering widens it over the page, the ☰ toggle keeps it open.
        Assert.Equal("Left", (string?)bar.Attribute("HorizontalAlignment"));
        Assert.Equal("{Binding IsSideBarShown, Converter={StaticResource BoolToVisibility}}", (string?)bar.Attribute("Visibility"));
        var text = bar.ToString();
        Assert.Contains("IsMouseOver", text, StringComparison.Ordinal);
        Assert.Contains("{Binding IsSideBarExpanded}", text, StringComparison.Ordinal);
        Assert.Contains("{Binding ToggleSideBarCommand}", text, StringComparison.Ordinal);
        Assert.Contains("{Binding ShowDecksCommand}", text, StringComparison.Ordinal);
        Assert.Contains("{Binding ShowHiddenGemsCommand}", text, StringComparison.Ordinal);
        Assert.Contains(window.Descendants(Presentation + "DataTemplate"), template => (string?)template.Attribute("DataType") == "{x:Type local:HiddenGemsViewModel}");
    }

    private static UiHarness Harness()
    {
        var harness = new UiHarness();
        harness.HiddenGemSource.Gems = new HiddenGemCollection(
            ["Win condition", "Drain"],
            [
                new HiddenGem("Sanguine Bond", "Drain", "Lifegain becomes a kill."),
                new HiddenGem("Smothering Tithe", "Ramp", "Treasure on every draw."),
                new HiddenGem("Unknown Card", "Ramp", ""),
            ]);
        harness.Catalog.AddPrinting(Bond, "M10", "87", new DateOnly(2009, 7, 17));
        harness.Catalog.AddPrinting(Tithe, "MH1", "1", new DateOnly(2019, 6, 14));
        return harness;
    }
}
