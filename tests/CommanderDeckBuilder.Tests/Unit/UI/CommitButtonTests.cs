using System.Xml.Linq;
using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

public sealed class CommitButtonTests
{
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");

    [Fact]
    public async Task ANewDeckHasNoPendingChanges()
    {
        var (_, main) = await DeckZonesViewModelTests.OpenDeckAsync();

        Assert.False(main.HasPendingChanges);
        Assert.False(new UiHarness().CreateMainViewModel().HasPendingChanges);
    }

    [Fact]
    public async Task AddingACardLightsTheCommitButtonImmediately()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        var changed = new List<string?>();
        main.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        DeckZonesViewModelTests.Add(harness, SolRing);

        Assert.True(main.HasPendingChanges);
        Assert.Contains(nameof(main.HasPendingChanges), changed);
    }

    [Fact]
    public async Task ATagChangeLightsTheCommitButton()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, SolRing);
        harness.Session.Deck!.MarkAsClean();
        var entry = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single();

        main.TagEditor.SelectCommand.Execute(entry);
        main.TagEditor.NewTag = "#Ramp";
        main.TagEditor.AddTagCommand.Execute(null);

        Assert.True(main.HasPendingChanges);
    }

    [Fact]
    public async Task CommitStaysDisabledUntilVersionControlExists()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, SolRing);

        Assert.False(main.CommitCommand.CanExecute(null));
    }

    [Fact]
    public void CommitButtonSitsInTheFooterAndGlowsWithTheAccentWhenThereArePendingChanges()
    {
        var window = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/MainWindow.xaml"));

        var button = Assert.Single(window.Descendants().Where(element => element.Name.LocalName == "Button"
            && (string?)element.Attribute("Content") == "Commit"));
        Assert.Equal("{Binding CommitCommand}", (string?)button.Attribute("Command"));
        Assert.Equal("Right", (string?)button.Attribute("DockPanel.Dock"));
        var trigger = Assert.Single(button.Descendants().Where(element => element.Name.LocalName == "DataTrigger"));
        Assert.Equal("{Binding HasPendingChanges}", (string?)trigger.Attribute("Binding"));
        var glow = Assert.Single(trigger.Descendants().Where(element => element.Name.LocalName == "DropShadowEffect"));
        Assert.Equal("{DynamicResource ThemeAccentColor}", (string?)glow.Attribute("Color"));
    }
}
