using System.Xml.Linq;
using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Right-click > Copy card name (round 6, R1).
public sealed class CopyCardNameTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public async Task CopyCardNamePutsTheNameOnTheClipboard()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, Cards.Card("Sol Ring", "", "Artifact"));
        var solRing = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single(entry => entry.CardName == "Sol Ring");

        main.Zones.CopyNameCommand.Execute(solRing);

        Assert.Equal("Sol Ring", harness.Clipboard.Text);
        Assert.Null(main.Zones.ErrorMessage);
    }

    [Fact]
    public async Task ABusyClipboardIsReportedWhenCopyingAName()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        DeckZonesViewModelTests.Add(harness, Cards.Card("Sol Ring", "", "Artifact"));
        var solRing = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single(entry => entry.CardName == "Sol Ring");
        harness.Clipboard.Fails = true;

        main.Zones.CopyNameCommand.Execute(solRing);

        Assert.Equal("The clipboard is busy (another program is using it). Try again.", main.Zones.ErrorMessage);
    }

    [Fact]
    public void TheEntryMenuOffersCopyCardName()
    {
        var menu = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"))
            .Descendants(Presentation + "DataTemplate")
            .Single(template => template.Attributes().Any(attribute => attribute.Value == "DeckEntryTemplate"))
            .Descendants(Presentation + "ContextMenu").Single();

        Assert.Contains(menu.Elements(Presentation + "MenuItem"), item =>
            (string?)item.Attribute("Header") == "Copy card name" && (string?)item.Attribute("Command") == "{Binding Zones.CopyNameCommand}");
    }
}
