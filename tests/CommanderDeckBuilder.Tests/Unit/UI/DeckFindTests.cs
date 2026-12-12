using System.Windows.Controls;
using System.Windows.Documents;
using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Find in deck: Ctrl+F opens a bar, matching words are highlighted, F3 moves between the cards (round 11, R2).
public sealed class DeckFindTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");
    private static readonly CardSearchResult Wishes = Cards.Card("Ring of Three Wishes", "");
    private static readonly CardSearchResult Signet = Cards.Card("Arcane Signet", "");
    private static readonly CardSearchResult Shock = Cards.Card("Shock", "R", "Instant");

    [Fact]
    public async Task OpeningTheBarShowsItWithoutHighlightingAnything()
    {
        var (_, main) = await DeckAsync();

        main.Find.OpenCommand.Execute(null);

        Assert.True(main.Find.IsOpen);
        Assert.Equal(string.Empty, main.Find.HighlightQuery);
        Assert.Null(main.Find.CurrentEntry);
    }

    [Fact]
    public async Task TypingFindsTheMatchingCardsOfTheShownTabInTheirOrder()
    {
        var (_, main) = await DeckAsync();
        main.Find.OpenCommand.Execute(null);

        main.Find.Query = "ring";

        var shown = DeckZonesViewModelTests.Tab(main, DeckZone.Mainboard).Groups.SelectMany(group => group.Entries)
            .Where(entry => entry.CardName is "Sol Ring" or "Ring of Three Wishes").ToArray();
        Assert.Equal(shown, main.Find.Matches);
        Assert.Same(shown[0], main.Find.CurrentEntry);
        Assert.Equal("1 of 2", main.Find.StatusText);
        Assert.Equal("ring", main.Find.HighlightQuery);
    }

    [Fact]
    public async Task NextAndPreviousMoveBetweenTheMatchesAndWrapAround()
    {
        var (_, main) = await DeckAsync();
        main.Find.OpenCommand.Execute(null);
        main.Find.Query = "ring";
        var matches = main.Find.Matches.ToArray();

        main.Find.NextCommand.Execute(null);
        Assert.Same(matches[1], main.Find.CurrentEntry);
        Assert.Equal("2 of 2", main.Find.StatusText);
        main.Find.NextCommand.Execute(null);
        Assert.Same(matches[0], main.Find.CurrentEntry);
        main.Find.PreviousCommand.Execute(null);
        Assert.Same(matches[1], main.Find.CurrentEntry);
    }

    [Fact]
    public async Task AQueryWithoutMatchesSaysSo()
    {
        var (_, main) = await DeckAsync();
        main.Find.OpenCommand.Execute(null);

        main.Find.Query = "bolt";

        Assert.Empty(main.Find.Matches);
        Assert.Null(main.Find.CurrentEntry);
        Assert.Equal("No matches", main.Find.StatusText);
    }

    [Fact]
    public async Task ClosingTheBarRemovesTheHighlight()
    {
        var (_, main) = await DeckAsync();
        main.Find.OpenCommand.Execute(null);
        main.Find.Query = "ring";

        main.Find.CloseCommand.Execute(null);

        Assert.False(main.Find.IsOpen);
        Assert.Equal(string.Empty, main.Find.HighlightQuery);
        Assert.Empty(main.Find.Matches);
        Assert.Null(main.Find.CurrentEntry);
    }

    [Fact]
    public async Task F3WithTheBarClosedOpensIt()
    {
        var (_, main) = await DeckAsync();

        main.Find.NextCommand.Execute(null);

        Assert.True(main.Find.IsOpen);
    }

    [Fact]
    public async Task AnotherTabOrAnEditOfTheDeckFindsAgain()
    {
        var (harness, main) = await DeckAsync();
        main.Find.OpenCommand.Execute(null);
        main.Find.Query = "s";
        main.Find.NextCommand.Execute(null);
        var current = main.Find.CurrentEntry;

        DeckZonesViewModelTests.Add(harness, Cards.Card("Swords to Plowshares", "W", "Instant"));
        Assert.Same(current, main.Find.CurrentEntry); // the current card stays current
        Assert.Contains(main.Find.Matches, entry => entry.CardName == "Swords to Plowshares");

        main.Zones.SelectedTab = DeckZonesViewModelTests.Tab(main, DeckZone.Sideboard);
        Assert.Empty(main.Find.Matches);
    }

    [Fact]
    public void TheBuilderBindsCtrlFF3AndShiftF3()
    {
        var bindings = Xaml().Root!.Descendants(Presentation + "KeyBinding")
            .Select(binding => ((string?)binding.Attribute("Modifiers") ?? string.Empty, (string?)binding.Attribute("Key"), (string?)binding.Attribute("Command")))
            .ToArray();

        Assert.Contains(("Ctrl", "F", "{Binding Find.OpenCommand}"), bindings);
        Assert.Contains((string.Empty, "F3", "{Binding Find.NextCommand}"), bindings);
        Assert.Contains(("Shift", "F3", "{Binding Find.PreviousCommand}"), bindings);
        Assert.Contains((string.Empty, "Enter", "{Binding Find.NextCommand}"), bindings);
        Assert.Contains(("Shift", "Enter", "{Binding Find.PreviousCommand}"), bindings);
        Assert.Contains((string.Empty, "Escape", "{Binding Find.CloseCommand}"), bindings);
    }

    [Fact]
    public void TheCardNameIsDrawnWithTheHighlight()
    {
        var name = Xaml().Descendants(Presentation + "DataTemplate")
            .Single(template => (string?)template.Attribute(XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml") + "Key") == "DeckEntryTemplate")
            .Descendants(Presentation + "TextBlock")
            .Single(text => text.Attributes().Any(attribute => attribute.Name.LocalName == "HighlightedText.Text"));

        Assert.Equal("{Binding CardName}", name.Attributes().Single(attribute => attribute.Name.LocalName == "HighlightedText.Text").Value);
        Assert.Equal("{Binding DataContext.Find.HighlightQuery, RelativeSource={RelativeSource AncestorType=local:DeckBuilderView}}",
            name.Attributes().Single(attribute => attribute.Name.LocalName == "HighlightedText.Query").Value);
    }

    [Fact]
    public void HighlightedTextSplitsTheNameIntoRuns()
    {
        Sta.Run(() =>
        {
            var text = new TextBlock();
            text.Resources["FindHighlightBrush"] = System.Windows.Media.Brushes.Yellow;
            text.Resources["FindHighlightForegroundBrush"] = System.Windows.Media.Brushes.Black;
            HighlightedText.SetText(text, "Sol Ring");
            HighlightedText.SetQuery(text, "ring");

            var runs = text.Inlines.Cast<Run>().ToArray();
            Assert.Equal(["Sol ", "Ring"], runs.Select(run => run.Text));
            Assert.Null(runs[0].Background);
            Assert.Same(System.Windows.Media.Brushes.Yellow, runs[1].Background);

            HighlightedText.SetQuery(text, string.Empty);
            Assert.Equal(["Sol Ring"], text.Inlines.Cast<Run>().Select(run => run.Text));
        });
    }

    private static async Task<(UiHarness Harness, MainWindowViewModel Main)> DeckAsync()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        foreach (var card in new[] { SolRing, Wishes, Signet, Shock })
        {
            DeckZonesViewModelTests.Add(harness, card);
        }

        return (harness, main);
    }

    private static XDocument Xaml() => XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));
}
