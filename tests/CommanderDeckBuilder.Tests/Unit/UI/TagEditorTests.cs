using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

public sealed class TagEditorTests
{
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");
    private static readonly CardSearchResult Shock = Cards.Card("Shock", "R", "Instant");

    [Fact]
    public async Task SelectingAnEntryShowsItsTags()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, SolRing);
        var entry = Single(main);
        harness.Session.Edit(deck => deck.AddTag(entry.SelectedPrintingScryfallId, "#Ramp"));

        await main.TagEditor.OpenCommand.ExecuteAsync(entry);

        Assert.Same(entry, main.TagEditor.SelectedEntry);
        Assert.Equal(["#ramp"], main.TagEditor.Tags);
    }

    [Fact]
    public async Task AddingATagNormalizesItAndClearsTheInput()
    {
        var (_, main, entry) = await SelectedSolRingAsync();

        main.TagEditor.NewTag = "  #Mana   Rock ";
        await main.TagEditor.AddTagCommand.ExecuteAsync(null);

        Assert.Equal(["#manarock"], entry.Tags);
        Assert.Equal(["#manarock"], main.TagEditor.Tags);
        Assert.Equal(string.Empty, main.TagEditor.NewTag);
    }

    [Fact]
    public async Task AGlobalTagKeepsItsPrefix()
    {
        var (_, main, entry) = await SelectedSolRingAsync();

        main.TagEditor.NewTag = "#!Staple";
        await main.TagEditor.AddTagCommand.ExecuteAsync(null);

        Assert.Equal(["#!staple"], entry.Tags);
    }

    [Fact]
    public async Task RemovingATagTakesItOffTheEntry()
    {
        var (_, main, entry) = await SelectedSolRingAsync();
        main.TagEditor.NewTag = "#Ramp";
        await main.TagEditor.AddTagCommand.ExecuteAsync(null);

        main.TagEditor.RemoveTagCommand.Execute("#ramp");

        Assert.Empty(entry.Tags);
        Assert.Empty(main.TagEditor.Tags);
    }

    [Fact]
    public async Task ATagWithoutHashIsRejectedWithAMessage()
    {
        var (_, main, entry) = await SelectedSolRingAsync();

        main.TagEditor.NewTag = "Ramp";
        await main.TagEditor.AddTagCommand.ExecuteAsync(null);

        Assert.Empty(entry.Tags);
        Assert.Contains("#", main.TagEditor.ErrorMessage);
        Assert.Equal("Ramp", main.TagEditor.NewTag);
    }

    [Fact]
    public async Task SuggestionsOfferTheDeckTagsMatchingTheInput()
    {
        var (harness, main, _) = await SelectedSolRingAsync();
        DeckZonesViewModelTests.Add(harness, Shock);
        var shock = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single(entry => entry.CardName == "Shock");
        harness.Session.Edit(deck => deck.AddTag(shock.SelectedPrintingScryfallId, "#Removal"));
        harness.Session.Edit(deck => deck.AddTag(shock.SelectedPrintingScryfallId, "#!Ramp"));

        main.TagEditor.NewTag = "r";

        Assert.Equal(["#!ramp", "#removal"], main.TagEditor.Suggestions);
    }

    [Fact]
    public async Task PickingASuggestionTagsTheSelectedCardWithIt()
    {
        var (_, main, entry) = await SelectedSolRingAsync();
        main.TagEditor.NewTag = "r";

        await main.TagEditor.PickTagCommand.ExecuteAsync("#!ramp");

        Assert.Equal(["#!ramp"], entry.Tags);
        Assert.Equal(string.Empty, main.TagEditor.NewTag);
    }

    [Fact]
    public async Task AddingATagTheEntryAlreadyHasLeavesTheDeckClean()
    {
        var (harness, main, entry) = await SelectedSolRingAsync();
        harness.Session.Edit(deck => deck.AddTag(entry.SelectedPrintingScryfallId, "#Ramp"));
        harness.Session.Deck!.MarkAsClean();

        main.TagEditor.NewTag = "#RAMP";
        await main.TagEditor.AddTagCommand.ExecuteAsync(null);

        Assert.False(harness.Session.Deck.IsDirty);
    }

    [Fact]
    public async Task EachZoneTurnsGroupingByTagOnAndOffOnItsOwn()
    {
        var (harness, main, entry) = await SelectedSolRingAsync();
        harness.Session.Edit(deck => deck.AddTag(entry.SelectedPrintingScryfallId, "#Ramp"));
        DeckZonesViewModelTests.Add(harness, Shock);
        var shock = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single(e => e.CardName == "Shock");
        harness.Session.Edit(deck => deck.AddTag(shock.SelectedPrintingScryfallId, "#Burn"));
        main.Zones.MoveToSideboardCommand.Execute(shock);

        main.Zones.TagsEnabled = true;

        Assert.Equal(["#ramp"], DeckZonesViewModelTests.Tab(main, DeckZone.Mainboard).Groups.Select(group => group.Name));
        Assert.Equal(["Instant"], DeckZonesViewModelTests.Tab(main, DeckZone.Sideboard).Groups.Select(group => group.Name));
        Assert.False(DeckZonesViewModelTests.Tab(main, DeckZone.Considering).TagsEnabled);

        main.Zones.SelectedTab = DeckZonesViewModelTests.Tab(main, DeckZone.Sideboard);
        Assert.False(main.Zones.TagsEnabled);
        main.Zones.TagsEnabled = true;

        Assert.Equal(["#burn"], DeckZonesViewModelTests.Tab(main, DeckZone.Sideboard).Groups.Select(group => group.Name));
        main.Zones.SelectedTab = DeckZonesViewModelTests.Tab(main, DeckZone.Mainboard);
        Assert.True(main.Zones.TagsEnabled);
        main.Zones.TagsEnabled = false;
        Assert.Equal(["Artifact"], DeckZonesViewModelTests.Tab(main, DeckZone.Mainboard).Groups.Select(group => group.Name));
        Assert.True(DeckZonesViewModelTests.Tab(main, DeckZone.Sideboard).TagsEnabled);
        Assert.Null(typeof(CommanderDeckBuilder.UI.DeckZonesViewModel).GetProperty("TagFilter"));
        Assert.DoesNotContain("TagFilter", System.IO.File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml")));
    }

    [Fact]
    public async Task RemovingTheSelectedCardEmptiesTheEditor()
    {
        var (_, main, entry) = await SelectedSolRingAsync();

        main.Zones.RemoveCommand.Execute(entry);

        Assert.Null(main.TagEditor.SelectedEntry);
        Assert.Empty(main.TagEditor.Tags);
    }

    [Fact]
    public async Task CommandsWhoseButtonTheyRemoveAcceptTheDisconnectedItemWithoutCrashing()
    {
        // A menu item or button removed from its list gets {DisconnectedItem} as parameter; when its async command ends
        // WPF asks CanExecute with it again (the crash seen when a suggested tag was removed).
        var (_, main, _) = await SelectedSolRingAsync();
        var disconnected = System.Windows.Data.BindingOperations.DisconnectedSource;

        foreach (var command in new System.Windows.Input.ICommand[]
                 {
                     main.TagEditor.RemoveSuggestionCommand,
                     main.TagEditor.PickTagCommand,
                     main.Zones.ChangePrintingCommand,
                 })
        {
            command.CanExecute(disconnected);
            command.Execute(disconnected);
        }

        Assert.Empty(main.TagEditor.Tags);
    }

    private static async Task<(UiHarness, MainWindowViewModel, DeckCardEntry)> SelectedSolRingAsync()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, SolRing);
        var entry = Single(main);
        await main.TagEditor.OpenCommand.ExecuteAsync(entry);
        return (harness, main, entry);
    }

    private static DeckCardEntry Single(MainWindowViewModel main) =>
        DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single();
}
