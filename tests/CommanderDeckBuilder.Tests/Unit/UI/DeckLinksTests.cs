using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Links that take the open deck to a site: EDH Power Level (round 6, R8), MTG Print (round 9, R7).
public sealed class DeckLinksTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public void TheSitesAreEdhPowerLevelAndMtgPrint()
    {
        Assert.Equal(
            [
                ("EDH Power Level", "https://edhpowerlevel.com/", DeckListFormat.PlainText),
                ("MTG Print", "https://mtgprint.net/", DeckListFormat.PlainText),
            ],
            DeckSite.All.Select(site => (site.Name, site.Address.AbsoluteUri, site.Format)));
    }

    [Fact]
    public async Task MtgPrintGetsThePlainTextListAndOpens()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, Cards.Card("Sol Ring", ""));

        await main.Links.OpenCommand.ExecuteAsync(DeckSite.MtgPrint);

        Assert.Equal(new DeckExportService(harness.Printings).ToPlainText(harness.Session.Deck!), harness.Clipboard.Text);
        Assert.Equal([DeckSite.MtgPrint.Address], harness.Browser.Opened);
        Assert.Equal("Deck list copied: paste it on MTG Print to print proxies.", main.Links.Status);
    }

    [Fact]
    public async Task EdhPowerLevelGetsThePlainTextListAndOpens()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, Cards.Card("Sol Ring", ""));

        await main.Links.OpenCommand.ExecuteAsync(DeckSite.EdhPowerLevel);

        Assert.Equal(new DeckExportService(harness.Printings).ToPlainText(harness.Session.Deck!), harness.Clipboard.Text);
        Assert.Equal([DeckSite.EdhPowerLevel.Address], harness.Browser.Opened);
        Assert.Equal("Deck list copied: paste it on EDH Power Level.", main.Links.Status);
    }

    [Fact]
    public async Task ABusyClipboardStillOpensTheSiteAndSaysSo()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.Clipboard.Fails = true;

        await main.Links.OpenCommand.ExecuteAsync(DeckSite.EdhPowerLevel);

        Assert.Equal([DeckSite.EdhPowerLevel.Address], harness.Browser.Opened);
        Assert.Equal("The clipboard is busy: copy the deck with Export… and paste it on EDH Power Level.", main.Links.Status);
    }

    [Fact]
    public async Task WithoutADeckNothingOpens()
    {
        var harness = new UiHarness();
        var main = harness.CreateMainViewModel();

        await main.Links.OpenCommand.ExecuteAsync(DeckSite.EdhPowerLevel);

        Assert.Empty(harness.Browser.Opened);
        Assert.Null(harness.Clipboard.Text);
    }

    [Fact]
    public void TheHeaderLinksToEdhPowerLevelThenMtgPrintUnderIt()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));
        var buttons = view.Descendants(Presentation + "Button")
            .Where(button => (string?)button.Attribute("Command") == "{Binding Links.OpenCommand}")
            .ToArray();

        Assert.Equal(
            ["{x:Static local:DeckSite.EdhPowerLevel}", "{x:Static local:DeckSite.MtgPrint}"],
            buttons.Select(button => (string?)button.Attribute("CommandParameter")));
        // Under it: both in one vertical stack.
        Assert.Same(buttons[0].Parent, buttons[1].Parent);
        Assert.Null(buttons[0].Parent!.Attribute("Orientation"));
        Assert.DoesNotContain("Create on Moxfield", view.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("CommanderSalt", view.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EdhPowerLevelPlaytestBulkEditAndExportAreOneAlignedRow()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));
        var row = view.Descendants(Presentation + "Button")
            .Where(button => (string?)button.Attribute("Style") == "{StaticResource HeaderAction}")
            .Select(button => (string?)button.Attribute("Content"))
            .ToArray();

        Assert.Equal(["EDH Power Level ↗", "MTG Print ↗", "▶ Playtest", "Bulk edit…", "Export…"], row);
        var bulkEdit = Assert.Single(view.Descendants(Presentation + "Button"), button => (string?)button.Attribute("Command") == "{Binding BulkEditCommand}");
        Assert.Equal("{StaticResource HeaderAction}", (string?)bulkEdit.Attribute("Style"));
    }

    [Fact]
    public void HeaderActionsShareOneHeightAndTopAlignment()
    {
        var controls = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/Themes/Controls.xaml"));
        var style = Assert.Single(controls.Descendants(Presentation + "Style"),
            element => element.Attributes().Any(attribute => attribute.Name.LocalName == "Key" && attribute.Value == "HeaderAction"));
        var setters = style.Elements(Presentation + "Setter").ToDictionary(setter => (string)setter.Attribute("Property")!, setter => (string?)setter.Attribute("Value"));

        Assert.Equal("34", setters["Height"]);
        Assert.Equal("Top", setters["VerticalAlignment"]);
    }
}
