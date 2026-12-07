using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Links that take the open deck to a site: EDH Power Level (round 6, R8) and Moxfield (round 7, R2/R3).
public sealed class DeckLinksTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public void TheSitesAreEdhPowerLevelAndMoxfield()
    {
        Assert.Equal(
            [("EDH Power Level", "https://edhpowerlevel.com/", DeckListFormat.PlainText), ("Moxfield", "https://moxfield.com/decks/personal", DeckListFormat.Moxfield)],
            DeckSite.All.Select(site => (site.Name, site.Address.AbsoluteUri, site.Format)));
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
    public async Task MoxfieldGetsTheMoxfieldListAndSaysHowToImportIt()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, Cards.Card("Sol Ring", ""));

        await main.Links.OpenCommand.ExecuteAsync(DeckSite.Moxfield);

        Assert.Equal(await new DeckExportService(harness.Printings).ToMoxfieldAsync(harness.Session.Deck!), harness.Clipboard.Text);
        Assert.Equal([DeckSite.Moxfield.Address], harness.Browser.Opened);
        Assert.Equal("Deck list copied: on Moxfield choose Create Deck > Import and paste it.", main.Links.Status);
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
    public void TheHeaderLinksToEdhPowerLevelAndMoxfieldOnly()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));
        var buttons = view.Descendants(Presentation + "Button")
            .Where(button => (string?)button.Attribute("Command") == "{Binding Links.OpenCommand}")
            .Select(button => (string?)button.Attribute("CommandParameter"));

        Assert.Equal(["{x:Static local:DeckSite.EdhPowerLevel}", "{x:Static local:DeckSite.Moxfield}"], buttons);
        Assert.DoesNotContain("CommanderSalt", view.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
