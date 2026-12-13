using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief A click on a card row locks the preview on it; a click anywhere else, but the flip button, unlocks it (round 16).
public sealed class PreviewLockTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "", "Artifact");
    private static readonly CardSearchResult Signet = Cards.Card("Arcane Signet", "", "Artifact");

    [Fact]
    public async Task ALockedCardStaysInThePreviewWhileOtherRowsAndResultsAreHovered()
    {
        var (harness, main, solRing, signet) = await TwoCardsAsync();

        await main.LockEntryCommand.ExecuteAsync(solRing);
        await main.HoverEntryCommand.ExecuteAsync(signet);
        await main.HoverSearchResultCommand.ExecuteAsync(Signet);

        Assert.Same(solRing, main.LockedEntry);
        Assert.Equal(PathOf(harness, SolRing), main.Preview.SelectedPrintingImagePath);
    }

    [Fact]
    public async Task UnlockingGivesTheHoverBack()
    {
        var (harness, main, solRing, signet) = await TwoCardsAsync();
        await main.LockEntryCommand.ExecuteAsync(solRing);

        main.UnlockPreviewCommand.Execute(null);
        await main.HoverEntryCommand.ExecuteAsync(signet);

        Assert.Null(main.LockedEntry);
        Assert.Equal(PathOf(harness, Signet), main.Preview.SelectedPrintingImagePath);
    }

    [Fact]
    public async Task ClickingAnotherCardMovesTheLock()
    {
        var (harness, main, solRing, signet) = await TwoCardsAsync();
        await main.LockEntryCommand.ExecuteAsync(solRing);

        await main.LockEntryCommand.ExecuteAsync(signet);

        Assert.Same(signet, main.LockedEntry);
        Assert.Equal(PathOf(harness, Signet), main.Preview.SelectedPrintingImagePath);
    }

    [Fact]
    public async Task ClickingTheLockedCardAgainUnlocksIt()
    {
        var (harness, main, solRing, signet) = await TwoCardsAsync();
        await main.LockEntryCommand.ExecuteAsync(solRing);

        await main.LockEntryCommand.ExecuteAsync(solRing);
        await main.HoverEntryCommand.ExecuteAsync(signet);

        Assert.Null(main.LockedEntry);
        Assert.Equal(PathOf(harness, Signet), main.Preview.SelectedPrintingImagePath);
    }

    [Fact]
    public void TheLockedRowIsFilledWithTheSelectionColorOfTheBaseTheme()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));
        var row = view.Descendants(Presentation + "DataTemplate").Single(template => template.Attributes().Any(attribute => attribute.Value == "DeckEntryTemplate"));
        var locked = row.Descendants(Presentation + "DataTrigger")
            .Single(trigger => trigger.Descendants(Presentation + "Binding").Any(binding => (string?)binding.Attribute("Path") == "Tag.LockedEntry"));
        var setters = locked.Elements(Presentation + "Setter").Select(setter => ((string?)setter.Attribute("Property"), (string?)setter.Attribute("Value"))).ToArray();

        Assert.Contains(("Background", "{DynamicResource SelectedBackgroundBrush}"), setters);
        Assert.Contains(("BorderBrush", "{DynamicResource SelectedBrush}"), setters);
        // After the hover trigger, so the mouse over the locked row does not hide its color.
        var triggers = row.Descendants(Presentation + "Style").First().Element(Presentation + "Style.Triggers")!.Elements().ToList();
        Assert.True(triggers.IndexOf(locked) > triggers.FindIndex(trigger => trigger.Name.LocalName == "MultiDataTrigger"));
        Assert.Contains("SelectedBackgroundBrush", BaseThemeService.ResourceKeys);
        Assert.Contains("SelectedBrush", BaseThemeService.ResourceKeys);
    }

    [Fact]
    public async Task RemovingTheLockedCardUnlocks()
    {
        var (harness, main, solRing, _) = await TwoCardsAsync();
        await main.LockEntryCommand.ExecuteAsync(solRing);

        main.Zones.RemoveCommand.Execute(solRing);

        Assert.Null(main.LockedEntry);
    }

    [Fact]
    public async Task OpeningAnotherDeckUnlocks()
    {
        var (harness, main, solRing, _) = await TwoCardsAsync();
        await main.LockEntryCommand.ExecuteAsync(solRing);

        await harness.Session.CreateDeckAsync("Another", Cards.Krenko, null);

        Assert.Null(main.LockedEntry);
    }

    [Fact]
    public void TheViewLocksOnARowClickUnlocksOnAnyOtherClickAndOutlinesTheLockedRow()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));
        var row = view.Descendants(Presentation + "DataTemplate").Single(template => template.Attributes().Any(attribute => attribute.Value == "DeckEntryTemplate"))
            .Element(Presentation + "Border")!;

        Assert.Equal("DeckEntry_MouseLeftButtonUp", (string?)row.Attribute("MouseLeftButtonUp"));
        Assert.Equal("Builder_PreviewMouseDown", (string?)view.Root!.Attribute("PreviewMouseDown"));
        Assert.Contains(view.Descendants(Presentation + "Button"), button =>
            (string?)button.Attribute(XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml") + "Name") == "FlipButton"
            && (string?)button.Attribute("Command") == "{Binding Preview.FlipCommand}");
        Assert.Contains(row.Descendants(Presentation + "Binding"), binding => (string?)binding.Attribute("Path") == "Tag.LockedEntry");
        Assert.Contains(view.Descendants(Presentation + "ItemsControl").Where(items => (string?)items.Attribute("ItemsSource") == "{Binding CardSearch.Results}")
            .Descendants(), element => element.Attributes().Any(attribute => attribute.Value == "SearchResult_MouseEnter"));
    }

    private static string PathOf(UiHarness harness, CardSearchResult card) =>
        FakeImageCacheService.PathFor(harness.Printings.Printings[Guid.Parse(card.OracleId)][0].ScryfallId);

    private static async Task<(UiHarness Harness, MainWindowViewModel Main, DeckCardEntry SolRing, DeckCardEntry Signet)> TwoCardsAsync()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));
        harness.Printings.Add(Signet, "CMM", "300", new DateOnly(2023, 8, 4));
        DeckZonesViewModelTests.Add(harness, SolRing);
        DeckZonesViewModelTests.Add(harness, Signet);
        var entries = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard);
        return (harness, main, entries.Single(entry => entry.CardName == "Sol Ring"), entries.Single(entry => entry.CardName == "Arcane Signet"));
    }
}
