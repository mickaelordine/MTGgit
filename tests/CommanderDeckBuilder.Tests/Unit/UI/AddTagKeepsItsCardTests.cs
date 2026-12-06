using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief While the Add Tag popup is open the preview stays on the card being tagged, whatever row is under the mouse (round 5, R2).
public sealed class AddTagKeepsItsCardTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "", "Artifact");
    private static readonly CardSearchResult Signet = Cards.Card("Arcane Signet", "", "Artifact");

    [Fact]
    public async Task OpeningAddTagShowsTheTaggedCardAndHoveringOtherRowsDoesNotReplaceIt()
    {
        var (harness, main, solRing, signet) = await TwoCardsAsync();
        await main.HoverEntryCommand.ExecuteAsync(signet);

        await main.TagEditor.OpenCommand.ExecuteAsync(solRing);
        await main.PreviewUpdate;
        await main.HoverEntryCommand.ExecuteAsync(signet);

        Assert.Equal(FakeImageCacheService.PathFor(harness.Printings.Printings[Guid.Parse(SolRing.OracleId)][0].ScryfallId), main.Preview.SelectedPrintingImagePath);
    }

    [Fact]
    public async Task ClosingThePopupGivesTheHoverBack()
    {
        var (harness, main, solRing, signet) = await TwoCardsAsync();
        await main.TagEditor.OpenCommand.ExecuteAsync(solRing);

        main.TagEditor.CloseCommand.Execute(null);
        await main.HoverEntryCommand.ExecuteAsync(signet);

        Assert.Equal(FakeImageCacheService.PathFor(harness.Printings.Printings[Guid.Parse(Signet.OracleId)][0].ScryfallId), main.Preview.SelectedPrintingImagePath);
    }

    [Fact]
    public void RowsAreNotHighlightedUnderTheMouseWhileThePopupIsOpen()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));
        var row = view.Descendants(Presentation + "DataTemplate").Single(template => template.Attributes().Any(attribute => attribute.Value == "DeckEntryTemplate"));

        Assert.DoesNotContain(row.Descendants(Presentation + "Trigger"), trigger => (string?)trigger.Attribute("Property") == "IsMouseOver");
        var hover = Assert.Single(row.Descendants(Presentation + "MultiDataTrigger"));
        Assert.Contains(hover.Descendants(Presentation + "Condition"), condition =>
            (string?)condition.Attribute("Binding") == "{Binding Tag.TagEditor.IsOpen, RelativeSource={RelativeSource Self}}" && (string?)condition.Attribute("Value") == "False");
    }

    private static async Task<(UiHarness Harness, MainWindowViewModel Main, DeckCardEntry SolRing, DeckCardEntry Signet)> TwoCardsAsync()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));
        harness.Printings.Add(Signet, "CMM", "300", new DateOnly(2023, 8, 4));
        DeckZonesViewModelTests.Add(harness, SolRing);
        DeckZonesViewModelTests.Add(harness, Signet);
        var entries = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard);
        return (harness, main, entries.Single(entry => entry.CardName == "Sol Ring"), entries.Single(entry => entry.CardName == "Arcane Signet"));
    }
}
