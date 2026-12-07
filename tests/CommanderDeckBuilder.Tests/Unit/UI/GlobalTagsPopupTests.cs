using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The Add Tag popup offers every global tag of the library, whichever deck used it (round 7, R4).
public sealed class GlobalTagsPopupTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public async Task AddTagInAnotherDeckListsEveryGlobalTagOfTheLibrary()
    {
        var (harness, main, entry) = await DeckWithAnotherTaggedDeckAsync();
        await harness.TagUsages.RecordAsync(new TagUsage("#!ramp", Guid.NewGuid(), harness.Time.GetUtcNow()));

        await main.TagEditor.OpenCommand.ExecuteAsync(entry);

        Assert.Equal(["#!counter", "#!mill", "#!ramp"], main.TagEditor.GlobalTags);
    }

    [Fact]
    public async Task TypingSuggestsTheGlobalTagsOfOtherDecks()
    {
        var (_, main, entry) = await DeckWithAnotherTaggedDeckAsync();
        await main.TagEditor.OpenCommand.ExecuteAsync(entry);

        main.TagEditor.NewTag = "#!mi";

        Assert.Equal(["#!mill"], main.TagEditor.Suggestions);
    }

    [Fact]
    public async Task AGlobalTagTheCardAlreadyHasIsNotOfferedAgain()
    {
        var (_, main, entry) = await DeckWithAnotherTaggedDeckAsync();
        await main.TagEditor.OpenCommand.ExecuteAsync(entry);

        await main.TagEditor.PickTagCommand.ExecuteAsync("#!mill");

        Assert.Equal(["#!mill"], entry.Tags);
        Assert.Equal(["#!counter"], main.TagEditor.GlobalTags);
    }

    [Fact]
    public async Task GlobalTagsThatCannotBeReadAreReported()
    {
        var (harness, main, entry) = await DeckWithAnotherTaggedDeckAsync();
        harness.Decks.ListFails = true;

        await main.TagEditor.OpenCommand.ExecuteAsync(entry);

        Assert.Empty(main.TagEditor.GlobalTags);
        Assert.StartsWith("Global tags could not be read:", main.TagEditor.ErrorMessage);
    }

    [Fact]
    public void ThePopupListsTheGlobalTagsAsOneClickChoices()
    {
        var list = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"))
            .Descendants(Presentation + "ItemsControl").Single(items => (string?)items.Attribute("ItemsSource") == "{Binding TagEditor.GlobalTags}");

        var button = list.Descendants(Presentation + "Button").Single();
        Assert.Equal("{Binding DataContext.TagEditor.PickTagCommand, RelativeSource={RelativeSource AncestorType=local:DeckBuilderView}}", (string?)button.Attribute("Command"));
    }

    /// \brief A saved deck whose cards carry #!mill and #!counter (and a local #goblins), then a new open deck with Sol Ring.
    private static async Task<(UiHarness Harness, MainWindowViewModel Main, DeckCardEntry Entry)> DeckWithAnotherTaggedDeckAsync()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        var other = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));
        other.AddCard("o-x", "p-x", DeckZone.Mainboard, ["#!mill", "#!counter", "#goblins"]);
        await harness.Decks.SaveAsync(Guid.NewGuid(), "Other", other);
        DeckZonesViewModelTests.Add(harness, Cards.Card("Sol Ring", ""));
        return (harness, main, DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single());
    }
}
