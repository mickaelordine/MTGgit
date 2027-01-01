using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief "Find similar" under the big card opens a tab with the cards of a similar text (similar cards, slice 4).
public sealed class SimilarCardsTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "", "Artifact");
    private static readonly CardSearchResult ThranDynamo = Cards.Card("Thran Dynamo", "", "Artifact") with { ManaValue = 4 };
    private static readonly CardSearchResult SisaysRing = Cards.Card("Sisay's Ring", "", "Artifact") with { ManaValue = 4 };

    [Fact]
    public async Task FindSimilarOpensItsTabWithTheSimilarCardsOfTheLockedCard()
    {
        var (harness, main, solRing) = await LockedSolRingAsync();

        await main.FindSimilarCommand.ExecuteAsync(null);

        Assert.Same(main.Similar, main.SelectedSection);
        Assert.Same(main.Similar, main.Sections[^1]);
        Assert.False(main.IsZoneShown);
        Assert.Equal("Sol Ring", main.Similar.SourceName);
        Assert.Equal(["Thran Dynamo", "Sisay's Ring"], main.Similar.Results.Select(row => row.Card.Name));
        Assert.Equal(("93%", "Mana"), (main.Similar.Results[0].ScoreText, main.Similar.Results[0].EffectsText));
        var request = Assert.Single(harness.Similarity.Requests);
        Assert.Equal((solRing.OracleId, harness.Session.EffectiveColorIdentity), (request.OracleId, request.CommanderIdentity));
        Assert.Contains(solRing.OracleId, request.ExcludedOracleIds);
    }

    [Fact]
    public async Task FindSimilarNeedsALockedCardAndGivesTheHoverBack()
    {
        var (_, main, _) = await LockedSolRingAsync();
        Assert.True(main.FindSimilarCommand.CanExecute(null));

        await main.FindSimilarCommand.ExecuteAsync(null);

        Assert.Null(main.LockedEntry);
        Assert.False(main.FindSimilarCommand.CanExecute(null));
    }

    [Fact]
    public async Task TheTabIsOpenedOnceAndClosingItShowsTheLastZone()
    {
        var (_, main, solRing) = await LockedSolRingAsync();
        await main.FindSimilarCommand.ExecuteAsync(null);
        await main.LockEntryCommand.ExecuteAsync(solRing);
        await main.FindSimilarCommand.ExecuteAsync(null);
        Assert.Single(main.Sections, section => ReferenceEquals(section, main.Similar));

        main.CloseSimilarCommand.Execute(null);

        Assert.DoesNotContain(main.Similar, main.Sections);
        Assert.Same(main.Zones.SelectedTab, main.SelectedSection);
    }

    [Fact]
    public async Task OpeningAnotherDeckTakesTheTabAway()
    {
        var (harness, main, _) = await LockedSolRingAsync();
        await main.FindSimilarCommand.ExecuteAsync(null);

        await harness.Session.CreateDeckAsync("Another", Cards.Krenko, null);

        Assert.DoesNotContain(main.Similar, main.Sections);
        Assert.Equal(7, main.Sections.Count);
    }

    [Theory]
    [InlineData(DeckZone.Mainboard)]
    [InlineData(DeckZone.Sideboard)]
    [InlineData(DeckZone.Considering)]
    public async Task ASimilarCardIsAddedToTheChosenZoneInItsCheapestPrintingAndStaysMarked(DeckZone zone)
    {
        var (harness, main, _) = await LockedSolRingAsync();
        harness.Printings.Add(ThranDynamo, "NEW", "1", new DateOnly(2025, 1, 1), new CardPrice(9m, null));
        var cheap = harness.Printings.Add(ThranDynamo, "OLD", "2", new DateOnly(2010, 1, 1), new CardPrice(1m, null));
        await main.FindSimilarCommand.ExecuteAsync(null);
        var row = main.Similar.Results[0];
        Assert.Null(row.AddedTo);

        await (zone switch
        {
            DeckZone.Mainboard => main.Similar.AddToMainboardCommand,
            DeckZone.Sideboard => main.Similar.AddToSideboardCommand,
            _ => main.Similar.AddToConsideringCommand,
        }).ExecuteAsync(row);

        var entry = Assert.Single(harness.Session.Deck!.Entries, entry => entry.OracleId == ThranDynamo.OracleId);
        Assert.Equal((zone, cheap.ScryfallId.ToString("D"), 1), (entry.Zone, entry.SelectedPrintingScryfallId, entry.Quantity));
        Assert.Same(row, main.Similar.Results[0]);
        Assert.Equal($"✓ {zone}", row.AddedTo);
        Assert.Same(main.Similar, main.SelectedSection);
    }

    [Fact]
    public async Task RemovingAnAddedCardLetsItBeAddedAgain()
    {
        var (harness, main, _) = await LockedSolRingAsync();
        harness.Printings.Add(ThranDynamo, "TST", "1", new DateOnly(2025, 1, 1));
        await main.FindSimilarCommand.ExecuteAsync(null);
        var row = main.Similar.Results[0];
        await main.Similar.AddToConsideringCommand.ExecuteAsync(row);

        main.Zones.RemoveCommand.Execute(harness.Session.Deck!.Entries.Single(entry => entry.OracleId == ThranDynamo.OracleId));

        Assert.Null(row.AddedTo);
    }

    [Fact]
    public async Task ACardWithoutPrintingsIsNotAddedAndSaysWhy()
    {
        var (_, main, _) = await LockedSolRingAsync();
        await main.FindSimilarCommand.ExecuteAsync(null);

        await main.Similar.AddToMainboardCommand.ExecuteAsync(main.Similar.Results[0]);

        Assert.Equal("Thran Dynamo has no known printing and cannot be added.", main.Similar.StatusMessage);
    }

    [Fact]
    public async Task ChoosingEffectsSearchesAgainForTheCardsWithAllOfThem()
    {
        var (harness, main, _) = await LockedSolRingAsync();
        harness.Similarity.Effects = ["Mana", "Untap"];
        await main.FindSimilarCommand.ExecuteAsync(null);
        Assert.Equal(["Mana", "Untap"], main.Similar.Effects.Select(effect => effect.Name));
        Assert.All(main.Similar.Effects, effect => Assert.False(effect.IsRequired));

        main.Similar.Effects[1].IsRequired = true;
        await main.Similar.Update;

        Assert.Equal(["Untap"], harness.Similarity.Requests[^1].RequiredEffects);
        Assert.True(main.Similar.Effects[1].IsRequired);
    }

    [Fact]
    public async Task NothingFoundAnUnknownCardAndAFailureAreExplained()
    {
        var (harness, main, solRing) = await LockedSolRingAsync();
        harness.Similarity.Found = [];
        await main.FindSimilarCommand.ExecuteAsync(null);
        Assert.Equal("No similar cards in this deck's colors.", main.Similar.StatusMessage);

        harness.Similarity.Found = null;
        await main.Similar.ShowAsync(solRing);
        Assert.Equal("Sol Ring is not in the card database.", main.Similar.StatusMessage);

        harness.Similarity.Failure = new InvalidOperationException("disk error");
        await main.Similar.ShowAsync(solRing);
        Assert.Equal("The search failed: disk error", main.Similar.StatusMessage);
        Assert.False(main.Similar.IsSearching);
    }

    [Fact]
    public async Task ASlowSearchDoesNotReplaceTheResultsOfANewerOne()
    {
        var (harness, main, solRing) = await LockedSolRingAsync();
        var gate = harness.Similarity.HoldNext();
        var slow = main.Similar.ShowAsync(solRing);
        Assert.True(main.Similar.IsSearching);
        harness.Similarity.Found = [new SimilarCard(SisaysRing, 0.5, [])];
        await main.Similar.ShowAsync(solRing);

        gate.SetResult();
        await slow;

        Assert.Equal("Sisay's Ring", Assert.Single(main.Similar.Results).Card.Name);
    }

    [Fact]
    public void TheButtonIsUnderTheCardAndKeepsTheLockAndTheRowsHaveThreeZones()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));
        var button = view.Descendants(Presentation + "Button").Single(element => (string?)element.Attribute("Command") == "{Binding FindSimilarCommand}");
        Assert.Contains(button.Parent!.Descendants(Presentation + "Image"), image => (string?)image.Attribute("Source") == "{Binding Preview.SelectedPrintingImagePath}");
        Assert.Equal("FindSimilarButton", (string?)button.Attribute(XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml") + "Name"));
        Assert.Contains("FindSimilarButton", System.IO.File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml.cs")));

        // The rows are shared by every tab that suggests cards.
        var template = view.Descendants(Presentation + "DataTemplate").Single(element => (string?)element.Attribute(XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml") + "Key") == "SuggestionRow");
        var commands = template.Descendants(Presentation + "Button").Select(element => (string?)element.Attribute("Command")).ToArray();
        foreach (var zone in new[] { "Mainboard", "Sideboard", "Considering" })
        {
            Assert.Contains(commands, command => command!.Contains($"AddTo{zone}Command", StringComparison.Ordinal));
        }
    }

    private static async Task<(UiHarness Harness, MainWindowViewModel Main, DeckCardEntry SolRing)> LockedSolRingAsync()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.Similarity.Effects = ["Mana"];
        harness.Similarity.Found = [new SimilarCard(ThranDynamo, 0.93, ["Mana"]), new SimilarCard(SisaysRing, 0.9, ["Mana"])];
        harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));
        DeckZonesViewModelTests.Add(harness, SolRing);
        var entry = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single();
        await main.LockEntryCommand.ExecuteAsync(entry);
        return (harness, main, entry);
    }
}
