using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Links to the power-level sites with your deck (round 6, R8).
public sealed class PowerLevelTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public void TheSitesAreEdhPowerLevelAndCommanderSalt()
    {
        Assert.Equal(
            [("EDH Power Level", "https://edhpowerlevel.com/"), ("Commander Salt", "https://www.commandersalt.com/")],
            PowerLevelSite.All.Select(site => (site.Name, site.Address.AbsoluteUri)));
    }

    [Fact]
    public async Task OpeningASiteCopiesTheDeckListAndOpensTheSite()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, Cards.Card("Sol Ring", ""));

        main.PowerLevel.OpenCommand.Execute(PowerLevelSite.EdhPowerLevel);

        Assert.Equal(new DeckExportService(harness.Printings).ToPlainText(harness.Session.Deck!), harness.Clipboard.Text);
        Assert.Equal([PowerLevelSite.EdhPowerLevel.Address], harness.Browser.Opened);
        Assert.Equal("Deck list copied: paste it on EDH Power Level.", main.PowerLevel.Status);
    }

    [Fact]
    public async Task ABusyClipboardStillOpensTheSiteAndSaysSo()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.Clipboard.Fails = true;

        main.PowerLevel.OpenCommand.Execute(PowerLevelSite.CommanderSalt);

        Assert.Equal([PowerLevelSite.CommanderSalt.Address], harness.Browser.Opened);
        Assert.Equal("The clipboard is busy: copy the deck with Export… and paste it on Commander Salt.", main.PowerLevel.Status);
    }

    [Fact]
    public void WithoutADeckNothingOpens()
    {
        var harness = new UiHarness();
        var main = harness.CreateMainViewModel();

        main.PowerLevel.OpenCommand.Execute(PowerLevelSite.EdhPowerLevel);

        Assert.Empty(harness.Browser.Opened);
        Assert.Null(harness.Clipboard.Text);
    }

    [Fact]
    public void TheHeaderLinksToBothSites()
    {
        var buttons = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml")).Descendants(Presentation + "Button")
            .Where(button => (string?)button.Attribute("Command") == "{Binding PowerLevel.OpenCommand}")
            .Select(button => (string?)button.Attribute("CommandParameter"));

        Assert.Equal(["{x:Static local:PowerLevelSite.EdhPowerLevel}", "{x:Static local:PowerLevelSite.CommanderSalt}"], buttons);
    }
}
