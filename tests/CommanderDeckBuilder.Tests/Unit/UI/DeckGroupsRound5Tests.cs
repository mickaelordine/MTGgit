using System.Windows.Media;
using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Group headers with counts and tag colors, tagging by drag-and-drop, zone headers (round 5, R1/R3/R4/R5).
public sealed class DeckGroupsRound5Tests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "", "Artifact");
    private static readonly CardSearchResult Signet = Cards.Card("Arcane Signet", "", "Artifact");

    // ---- R3: tag colors ----

    [Fact]
    public async Task TheZonesKnowTheColorOfEveryTagOfTheDeck()
    {
        var (harness, main, solRing, _) = await TwoCardsAsync();

        harness.Session.Edit(deck => deck.AddTag(solRing.SelectedPrintingScryfallId, "#Ramp", solRing.Zone));
        await main.Zones.TagColorsUpdate;

        Assert.Equal(TagPalette.Colors[0], main.Zones.TagColors["#ramp"]);
        Assert.Equal(TagPalette.Colors[0], harness.TagColors.Saved["#ramp"]);
    }

    [Fact]
    public async Task ATagColorThatCannotBeSavedIsReported()
    {
        var (harness, main, solRing, _) = await TwoCardsAsync();
        harness.TagColors.FailSaves = new InvalidOperationException("disk full");

        harness.Session.Edit(deck => deck.AddTag(solRing.SelectedPrintingScryfallId, "#Ramp", solRing.Zone));
        await main.Zones.TagColorsUpdate;

        Assert.Equal("Tag colors could not be saved: disk full", main.Zones.ErrorMessage);
    }

    [Fact]
    public void TheTagColorConverterPaintsTheStoredColor()
    {
        var converter = new TagColorConverter();
        var colors = new Dictionary<string, string> { ["#ramp"] = "#E8710A" };

        var brush = Assert.IsType<SolidColorBrush>(converter.Convert(["#ramp", colors], typeof(Brush), null!, null!));
        var none = Assert.IsType<SolidColorBrush>(converter.Convert(["#draw", colors], typeof(Brush), null!, null!));

        Assert.Equal(Color.FromRgb(0xE8, 0x71, 0x0A), brush.Color);
        Assert.Equal(Colors.Transparent, none.Color);
    }

    [Fact]
    public void TagColorsShowOnTheGroupHeaderTheCardRowsAndThePopupChips()
    {
        var view = View();
        var colored = view.Descendants(Presentation + "MultiBinding")
            .Where(binding => (string?)binding.Attribute("Converter") == "{StaticResource TagColor}")
            .ToArray();

        Assert.Equal(4, colored.Length); // group dot, group title (round 6), card-row dots, popup chips
        Assert.All(colored, binding => Assert.Contains(binding.Elements(Presentation + "Binding"), inner =>
            (string?)inner.Attribute("Path") == "DataContext.Zones.TagColors"));
    }

    // ---- R1: group counts ----

    [Fact]
    public void EveryGroupHeaderShowsItsCardCount()
    {
        var groups = GroupTemplate();

        Assert.Contains(groups.Descendants(Presentation + "TextBlock"), text => (string?)text.Attribute("Text") == "{Binding CardCount}");
        Assert.Contains(groups.Descendants(Presentation + "TextBlock"), text => (string?)text.Attribute("Text") == "{Binding Title}");
    }

    // ---- R5: drag a card onto a tag group ----

    [Fact]
    public async Task DroppingACardOnATagGroupGivesItThatTag()
    {
        var (harness, main, solRing, signet) = await TwoCardsAsync();
        main.Zones.TagsEnabled = true;
        harness.Session.Edit(deck => deck.AddTag(solRing.SelectedPrintingScryfallId, "#Ramp", solRing.Zone));
        var ramp = Group(main, "#ramp");

        Assert.True(main.Zones.CanTagByDrop(signet, ramp));
        main.Zones.TagByDrop(signet, ramp);

        Assert.Equal(["#ramp"], signet.Tags);
        Assert.Equal(["Arcane Signet", "Sol Ring"], Group(main, "#ramp").Entries.Select(entry => entry.CardName));
    }

    [Fact]
    public async Task OnlyATagGroupOfACardWithoutThatTagAcceptsTheDrop()
    {
        var (harness, main, solRing, signet) = await TwoCardsAsync();
        main.Zones.TagsEnabled = true;
        harness.Session.Edit(deck => deck.AddTag(solRing.SelectedPrintingScryfallId, "#Ramp", solRing.Zone));
        var ramp = Group(main, "#ramp");
        var untagged = Group(main, "Untagged: Artifact");

        Assert.False(main.Zones.CanTagByDrop(solRing, ramp));
        Assert.False(main.Zones.CanTagByDrop(signet, untagged));
        Assert.False(main.Zones.CanTagByDrop(null, ramp));
        main.Zones.TagsEnabled = false;
        Assert.False(main.Zones.CanTagByDrop(signet, ramp));

        main.Zones.TagByDrop(signet, untagged);
        Assert.Empty(signet.Tags);
    }

    [Fact]
    public void RowsCanBeDraggedAndGroupsAcceptTheDrop()
    {
        var groups = GroupTemplate();
        var row = View().Descendants(Presentation + "DataTemplate").Single(template => template.Attributes().Any(attribute => attribute.Value == "DeckEntryTemplate"));

        var target = groups.Descendants().Single(element => (string?)element.Attribute("AllowDrop") == "True");
        Assert.Equal(("Group_DragOver", "Group_Drop"), ((string?)target.Attribute("DragOver"), (string?)target.Attribute("Drop")));
        var source = row.Elements().Single();
        Assert.Equal(("DeckEntry_PreviewMouseLeftButtonDown", "DeckEntry_MouseMove"),
            ((string?)source.Attribute("PreviewMouseLeftButtonDown"), (string?)source.Attribute("MouseMove")));
    }

    // ---- R4: zone headers ----

    [Fact]
    public async Task AZoneTabHasItsNameAndItsCountApart()
    {
        var (_, main, _, _) = await TwoCardsAsync();

        var mainboard = DeckZonesViewModelTests.Tab(main, DeckZone.Mainboard);

        Assert.Equal(("Mainboard", 2), (mainboard.Name, mainboard.CardCount)); // Sol Ring + Arcane Signet (this Commander has no printing, so no card)
        var tabs = View().Descendants(Presentation + "TabControl").Single();
        var header = tabs.Descendants(Presentation + "Setter").Single(setter => (string?)setter.Attribute("Property") == "HeaderTemplate")
            .Descendants(Presentation + "DataTemplate").Single();
        Assert.Contains(header.Descendants(Presentation + "TextBlock"), text => (string?)text.Attribute("Text") == "{Binding Name}");
        Assert.Contains(header.Descendants(Presentation + "TextBlock"), text => (string?)text.Attribute("Text") == "{Binding CardCount}");
    }

    // ---- Round 6, R5/R6: group titles ----

    [Fact]
    public void AGroupTitleIsBigAndShowsTheTitleNotTheRawName()
    {
        var title = GroupTitle();

        Assert.Equal("17", (string?)title.Attribute("FontSize"));
        Assert.DoesNotContain(GroupTemplate().Descendants(Presentation + "TextBlock"), text => (string?)text.Attribute("Text") == "{Binding Name}");
    }

    [Fact]
    public void ATagGroupTitleTakesTheColorOfItsTagAndOtherGroupsKeepTheAccent()
    {
        var style = GroupTitle().Descendants(Presentation + "Style").Single();

        var foreground = style.Elements(Presentation + "Setter").Single(setter => (string?)setter.Attribute("Property") == "Foreground");
        var colored = foreground.Descendants(Presentation + "MultiBinding").Single();
        Assert.Equal("{StaticResource TagColor}", (string?)colored.Attribute("Converter"));
        Assert.Equal("Tag", (string?)colored.Elements(Presentation + "Binding").First().Attribute("Path"));
        var untagged = style.Descendants(Presentation + "DataTrigger").Single();
        Assert.Equal(("{Binding Tag}", "{x:Null}"), ((string?)untagged.Attribute("Binding"), (string?)untagged.Attribute("Value")));
        Assert.Equal("{DynamicResource ThemeAccentBrush}", (string?)untagged.Element(Presentation + "Setter")!.Attribute("Value"));
    }

    private static XElement GroupTitle() =>
        GroupTemplate().Descendants(Presentation + "TextBlock").Single(text => (string?)text.Attribute("Text") == "{Binding Title}");

    private static DeckViewGroup Group(MainWindowViewModel main, string name) =>
        DeckZonesViewModelTests.Tab(main, DeckZone.Mainboard).Groups.Single(group => group.Name == name);

    private static XDocument View() => XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));

    private static XElement GroupTemplate() =>
        View().Descendants(Presentation + "ItemsControl").Single(items => (string?)items.Attribute("ItemsSource") == "{Binding Groups}")
            .Element(Presentation + "ItemsControl.ItemTemplate")!.Element(Presentation + "DataTemplate")!;

    private static async Task<(UiHarness Harness, MainWindowViewModel Main, DeckCardEntry SolRing, DeckCardEntry Signet)> TwoCardsAsync()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, SolRing);
        DeckZonesViewModelTests.Add(harness, Signet);
        var entries = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard);
        return (harness, main, entries.Single(entry => entry.CardName == "Sol Ring"), entries.Single(entry => entry.CardName == "Arcane Signet"));
    }
}
