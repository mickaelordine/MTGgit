using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief "Add Tag…" (right-click menu) opens a popup with a text box, the recent tags and the card's tags.
public sealed class AddTagPopupTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");
    private static readonly CardSearchResult Krenko = Cards.Card("Krenko, Mob Boss", "R", "Legendary Creature — Goblin Warrior");

    [Fact]
    public async Task AddTagOpensThePopupWithTheCardTagsAndTheRecentTagsOfThisDeck()
    {
        var (harness, main, entry) = await SolRingDeckAsync();
        harness.Session.Edit(deck => deck.AddTag(entry.SelectedPrintingScryfallId, "#Ramp"));
        var otherDeck = Guid.NewGuid();
        await harness.TagUsages.RecordAsync(new TagUsage("#draw", harness.Session.DeckId!.Value, harness.Time.GetUtcNow()));
        await harness.TagUsages.RecordAsync(new TagUsage("#goblins", otherDeck, harness.Time.GetUtcNow().AddMinutes(1)));
        await harness.TagUsages.RecordAsync(new TagUsage("#!staple", otherDeck, harness.Time.GetUtcNow().AddMinutes(2)));

        await main.TagEditor.OpenCommand.ExecuteAsync(entry);

        Assert.True(main.TagEditor.IsOpen);
        Assert.Same(entry, main.TagEditor.SelectedEntry);
        Assert.Equal(["#ramp"], main.TagEditor.Tags);
        Assert.Equal(["#!staple", "#draw"], main.TagEditor.RecentTags);
    }

    [Fact]
    public async Task AddingATagRecordsItsUseAndPutsItFirst()
    {
        var (harness, main, entry) = await SolRingDeckAsync();
        await harness.TagUsages.RecordAsync(new TagUsage("#draw", harness.Session.DeckId!.Value, harness.Time.GetUtcNow()));
        await main.TagEditor.OpenCommand.ExecuteAsync(entry);
        harness.Time.Advance(TimeSpan.FromMinutes(1));

        main.TagEditor.NewTag = "#Ramp";
        await main.TagEditor.AddTagCommand.ExecuteAsync(null);

        Assert.Equal(["#ramp", "#draw"], main.TagEditor.RecentTags);
        var usage = Assert.Single(harness.TagUsages.Usages, usage => usage.Tag == "#ramp");
        Assert.Equal((harness.Session.DeckId!.Value, harness.Time.GetUtcNow()), (usage.DeckId, usage.UsedAt));
    }

    [Fact]
    public async Task ARecentTagIsAddedToTheCardWithOneClick()
    {
        var (harness, main, entry) = await SolRingDeckAsync();
        await harness.TagUsages.RecordAsync(new TagUsage("#!staple", Guid.NewGuid(), harness.Time.GetUtcNow()));
        await main.TagEditor.OpenCommand.ExecuteAsync(entry);

        await main.TagEditor.PickTagCommand.ExecuteAsync("#!staple");

        Assert.Equal(["#!staple"], entry.Tags);
    }

    [Fact]
    public async Task LocalTagsStayInTheirDeckWhileGlobalTagsFollowEveryDeck()
    {
        var harness = new UiHarness();
        var main = harness.CreateMainViewModel();
        await harness.Session.CreateDeckAsync("A", Krenko, null);
        DeckZonesViewModelTests.Add(harness, SolRing);
        var entry = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single();
        await main.TagEditor.OpenCommand.ExecuteAsync(entry);
        main.TagEditor.NewTag = "#ramp";
        await main.TagEditor.AddTagCommand.ExecuteAsync(null);
        harness.Time.Advance(TimeSpan.FromMinutes(1));
        main.TagEditor.NewTag = "#!staple";
        await main.TagEditor.AddTagCommand.ExecuteAsync(null);

        await harness.Session.CreateDeckAsync("B", Krenko, null);
        DeckZonesViewModelTests.Add(harness, SolRing);
        await main.TagEditor.OpenCommand.ExecuteAsync(DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single());

        Assert.Equal(["#!staple"], main.TagEditor.RecentTags);
    }

    [Fact]
    public async Task ClosingThePopupKeepsTheTags()
    {
        var (_, main, entry) = await SolRingDeckAsync();
        await main.TagEditor.OpenCommand.ExecuteAsync(entry);
        main.TagEditor.NewTag = "#ramp";
        await main.TagEditor.AddTagCommand.ExecuteAsync(null);

        main.TagEditor.CloseCommand.Execute(null);

        Assert.False(main.TagEditor.IsOpen);
        Assert.Equal(["#ramp"], entry.Tags);
    }

    [Fact]
    public async Task ATagUseThatCannotBeSavedIsReportedButTheTagStays()
    {
        var (harness, main, entry) = await SolRingDeckAsync();
        await main.TagEditor.OpenCommand.ExecuteAsync(entry);
        harness.TagUsages.Fails = true;

        main.TagEditor.NewTag = "#ramp";
        await main.TagEditor.AddTagCommand.ExecuteAsync(null);

        Assert.Equal(["#ramp"], entry.Tags);
        Assert.Equal("Recent tags could not be saved: disk full", main.TagEditor.ErrorMessage);
    }

    [Fact]
    public async Task RecentTagsThatCannotBeReadNeverShowAnotherDecksTags()
    {
        var harness = new UiHarness();
        var main = harness.CreateMainViewModel();
        await harness.Session.CreateDeckAsync("A", Krenko, null);
        DeckZonesViewModelTests.Add(harness, SolRing);
        await main.TagEditor.OpenCommand.ExecuteAsync(DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single());
        main.TagEditor.NewTag = "#ramp";
        await main.TagEditor.AddTagCommand.ExecuteAsync(null);
        await harness.Session.CreateDeckAsync("B", Krenko, null);
        DeckZonesViewModelTests.Add(harness, SolRing);
        harness.TagUsages.ListFails = true;

        await main.TagEditor.OpenCommand.ExecuteAsync(DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single());

        Assert.Empty(main.TagEditor.RecentTags);
        Assert.Equal("Recent tags could not be read: database is locked", main.TagEditor.ErrorMessage);
    }

    [Fact]
    public void TheContextMenuOpensThePopupAndTheRightPanelIsGone()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));

        var addTag = Assert.Single(view.Descendants(Presentation + "MenuItem"), item => (string?)item.Attribute("Header") == "Add Tag…");
        Assert.Equal("{Binding TagEditor.OpenCommand}", (string?)addTag.Attribute("Command"));
        var popup = Assert.Single(view.Descendants(Presentation + "Popup"), popup => (string?)popup.Attribute("IsOpen") == "{Binding TagEditor.IsOpen}");
        Assert.Contains(popup.Descendants(Presentation + "ItemsControl"), items => (string?)items.Attribute("ItemsSource") == "{Binding TagEditor.RecentTags}");
        Assert.DoesNotContain(view.Descendants(), element => (string?)element.Attribute("Text") == "Selected card");
        Assert.DoesNotContain(view.Descendants(Presentation + "MouseBinding"),
            binding => ((string?)binding.Attribute("Command"))?.Contains("TagEditor.SelectCommand") == true);
    }

    private static async Task<(UiHarness Harness, MainWindowViewModel Main, DeckCardEntry Entry)> SolRingDeckAsync()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, SolRing);
        return (harness, main, DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single());
    }
}
