using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using static CommanderDeckBuilder.Tests.Cards;

namespace CommanderDeckBuilder.Tests;

/// \brief The builder header: deck name (click to rename), Commanders and identity.
public sealed class DeckHeaderTests
{
    [Fact]
    public async Task TheHeaderShowsTheDeckNameTheCommandersAndTheIdentity()
    {
        var harness = new UiHarness();
        var builder = harness.CreateMainViewModel();

        await harness.Session.CreateDeckAsync("Partner storm", Tymna, Kraum);

        Assert.Equal("Partner storm", builder.DeckName);
        Assert.Equal("Tymna the Weaver + Kraum, Ludevic's Opus", builder.CommanderNames);
        Assert.Equal("Yore", builder.IdentityName);
    }

    [Fact]
    public async Task RenamingTheDeckSavesTheNewNameWithoutMarkingChanges()
    {
        var (harness, builder) = await DeckZonesViewModelTests.OpenDeckAsync();
        var changed = new List<string?>();
        builder.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        builder.StartRenameCommand.Execute(null);
        Assert.True(builder.IsRenaming);
        Assert.Equal(Krenko.Name, builder.DraftName);
        builder.DraftName = "  Goblin swarm ";
        builder.ConfirmRenameCommand.Execute(null);
        await harness.Session.PendingSave;

        Assert.False(builder.IsRenaming);
        Assert.Equal("Goblin swarm", builder.DeckName);
        Assert.Contains(nameof(builder.DeckName), changed);
        Assert.Equal("Goblin swarm", harness.Decks.Saved[harness.Session.DeckId!.Value].Name);
        Assert.False(harness.Session.Deck!.IsDirty);
    }

    [Fact]
    public async Task ABlankNameIsRefusedAndTheEditStaysOpen()
    {
        var (_, builder) = await DeckZonesViewModelTests.OpenDeckAsync();
        builder.StartRenameCommand.Execute(null);

        builder.DraftName = "  ";
        builder.ConfirmRenameCommand.Execute(null);

        Assert.True(builder.IsRenaming);
        Assert.Equal("A deck needs a name.", builder.RenameError);
        Assert.Equal(Krenko.Name, builder.DeckName);
    }

    [Fact]
    public async Task CancellingTheRenameKeepsTheName()
    {
        var (_, builder) = await DeckZonesViewModelTests.OpenDeckAsync();
        builder.StartRenameCommand.Execute(null);
        builder.DraftName = "Other";

        builder.CancelRenameCommand.Execute(null);

        Assert.False(builder.IsRenaming);
        Assert.Equal(Krenko.Name, builder.DeckName);
    }

    [Fact]
    public void ClickingTheTitleStartsTheRename()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));

        Assert.Contains(view.Descendants(), element => element.Name.LocalName == "MouseBinding"
            && (string?)element.Attribute("Command") == "{Binding StartRenameCommand}");
        Assert.Contains(view.Descendants(), element => element.Name.LocalName == "KeyBinding"
            && (string?)element.Attribute("Key") == "Enter"
            && (string?)element.Attribute("Command") == "{Binding ConfirmRenameCommand}");
        Assert.Contains(view.Descendants(), element => element.Name.LocalName == "KeyBinding"
            && (string?)element.Attribute("Key") == "Escape"
            && (string?)element.Attribute("Command") == "{Binding CancelRenameCommand}");
    }

    [Fact]
    public void RenamingWithoutAnOpenDeckIsRefused()
    {
        var harness = new UiHarness();

        Assert.Throws<InvalidOperationException>(() => harness.Session.Rename("Anything"));
    }
}
