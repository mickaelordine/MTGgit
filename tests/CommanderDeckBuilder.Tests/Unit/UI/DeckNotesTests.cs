using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Personal notes about the deck, in their own section after Info, kept between sessions (deck notes, slice 1).
public sealed class DeckNotesTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public async Task NotesIsTheSectionAfterInfoAndHidesTheOrderBar()
    {
        var (_, main) = await DeckZonesViewModelTests.OpenDeckAsync();

        Assert.Same(main.Info, main.Sections[^4]);
        Assert.Same(main.Notes, main.Sections[^3]);
        Assert.Equal(("Notes", (int?)null), (main.Notes.Name, main.Notes.CardCount));
        main.SelectedSection = main.Notes;
        Assert.False(main.IsZoneShown);
    }

    [Fact]
    public async Task WritingNotesSavesThemWithoutTouchingTheDeck()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();

        main.Notes.Text = "Needs more draw";
        await main.Notes.Update;

        Assert.Equal("Needs more draw", harness.Decks.Notes[harness.Session.DeckId!.Value]);
        Assert.Equal("Needs more draw", harness.Session.Notes);
        Assert.False(main.HasPendingChanges);
        Assert.False(harness.Session.Deck!.IsDirty);
        Assert.False(main.CommitCommand.CanExecute(null));
    }

    [Fact]
    public async Task OpeningADeckShowsItsNotesAndANewDeckHasNone()
    {
        var harness = new UiHarness();
        var main = harness.CreateMainViewModel();
        var krenko = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));

        await harness.Session.OpenAsync(new SavedDeck(Guid.NewGuid(), "Goblins", krenko, GameRecord.None, "Play around wraths"));
        Assert.Equal("Play around wraths", main.Notes.Text);

        await harness.Session.OpenAsync(new SavedDeck(Guid.NewGuid(), "Other goblins", krenko));
        Assert.Equal(string.Empty, main.Notes.Text);
        Assert.Empty(harness.Decks.Notes);
    }

    [Fact]
    public async Task NotesThatCannotBeSavedAreReported()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.Decks.Fails = true;

        main.Notes.Text = "Lost?";
        await main.Notes.Update;

        Assert.Equal("Saving the deck failed: disk full", main.SaveError);
    }

    [Fact]
    public void TheNotesSectionIsAMultiLineTextBoxSavedAsYouType()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));
        var notes = view.Descendants().Single(element => element.Name.LocalName == "SectionTemplateSelector.NotesTemplate");
        var box = notes.Descendants(Presentation + "TextBox").Single();

        Assert.Equal(("{Binding Text, UpdateSourceTrigger=PropertyChanged}", "True"), ((string?)box.Attribute("Text"), (string?)box.Attribute("AcceptsReturn")));
        var orderBar = view.Descendants(Presentation + "StackPanel")
            .Single(panel => panel.Elements().Any(element => (string?)element.Attribute("IsChecked") == "{Binding Zones.TagsEnabled}"));
        Assert.Equal("{Binding IsZoneShown, Converter={StaticResource BoolToVisibility}}", (string?)orderBar.Attribute("Visibility"));
    }
}
