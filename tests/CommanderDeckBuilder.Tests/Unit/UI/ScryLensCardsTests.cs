using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief "ScryLens by Herz" under the big card and the "Suggested" tab, both asking the ScryLens model (ScryLens, slice 5).
public sealed class ScryLensCardsTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "", "Artifact");
    private static readonly CardSearchResult ThranDynamo = Cards.Card("Thran Dynamo", "", "Artifact") with { ManaValue = 4 };

    // Suite: the button and its tab
    [Fact]
    public async Task TheButtonOpensItsTabWithTheCardsForTheLockedCardInThisDeck()
    {
        var (harness, main, solRing) = await LockedSolRingAsync();

        await main.FindWithScryLensCommand.ExecuteAsync(null);

        Assert.Same(main.ScryLens, main.SelectedSection);
        Assert.Same(main.ScryLens, main.Sections[^1]);
        Assert.Null(main.LockedEntry);
        Assert.False(main.FindWithScryLensCommand.CanExecute(null));
        Assert.Equal("Sol Ring", main.ScryLens.SourceName);
        Assert.Equal(("Thran Dynamo", "100%", "Mana rock"), (main.ScryLens.Results[0].Card.Name, main.ScryLens.Results[0].ScoreText, main.ScryLens.Results[0].EffectsText));
        var request = Assert.Single(harness.ScryLens.Requests);
        Assert.Equal((solRing.OracleId, harness.Session.EffectiveColorIdentity), (request.SimilarToOracleId, request.CommanderIdentity));
        Assert.Equal([("Sol Ring", 1)], request.Mainboard);
        Assert.Equal(harness.Session.Deck!.Commanders.Select(commander => commander.Name), request.Commanders);
        Assert.Contains(solRing.OracleId, request.ExcludedOracleIds);
    }

    [Fact]
    public async Task ItLivesNextToFindSimilarAndEachTabClosesByItself()
    {
        var (_, main, solRing) = await LockedSolRingAsync();
        await main.FindSimilarCommand.ExecuteAsync(null);
        await main.LockEntryCommand.ExecuteAsync(solRing);
        await main.FindWithScryLensCommand.ExecuteAsync(null);
        Assert.Contains(main.Similar, main.Sections);

        main.CloseScryLensCommand.Execute(null);

        Assert.DoesNotContain(main.ScryLens, main.Sections);
        Assert.Contains(main.Similar, main.Sections);
        Assert.Same(main.Zones.SelectedTab, main.SelectedSection);
    }

    [Fact]
    public async Task AnUnknownCardNothingFoundAndAFailureAreExplained()
    {
        var (harness, main, solRing) = await LockedSolRingAsync();
        harness.ScryLens.Found = null;
        await main.ScryLens.ShowAsync(solRing);
        Assert.Equal("ScryLens does not know Sol Ring.", main.ScryLens.StatusMessage);

        harness.ScryLens.Found = [];
        await main.ScryLens.ShowAsync(solRing);
        Assert.Equal("ScryLens found no card for this deck.", main.ScryLens.StatusMessage);

        harness.ScryLens.Failure = new InvalidOperationException("no network");
        await main.ScryLens.ShowAsync(solRing);
        Assert.Equal("The search failed: no network", main.ScryLens.StatusMessage);
        Assert.False(main.ScryLens.IsSearching);
    }

    // Suite: the Suggested tab
    [Fact]
    public async Task SuggestedIsAlwaysInTheSwitcherAndAsksOnlyWhenOpened()
    {
        var (harness, main, _) = await LockedSolRingAsync();
        Assert.Same(main.Suggested, main.Sections[main.Sections.IndexOf(main.Notes) + 1]);
        Assert.Empty(harness.ScryLens.Requests);

        main.SelectedSection = main.Suggested;
        await main.Suggested.Update;

        Assert.Null(Assert.Single(harness.ScryLens.Requests).SimilarToOracleId);
        Assert.Equal("Thran Dynamo", Assert.Single(main.Suggested.Results).Card.Name);
    }

    [Fact]
    public async Task SuggestionsStayWhileCardsAreAddedAndAreRenewedAtTheNextVisit()
    {
        var (harness, main, _) = await LockedSolRingAsync();
        harness.Printings.Add(ThranDynamo, "TST", "1", new DateOnly(2025, 1, 1));
        main.SelectedSection = main.Suggested;
        await main.Suggested.Update;

        await main.Suggested.AddToMainboardCommand.ExecuteAsync(main.Suggested.Results[0]);
        Assert.Equal("✓ Mainboard", main.Suggested.Results[0].AddedTo);
        Assert.Single(harness.ScryLens.Requests);

        await RevisitAsync(main);
        Assert.Equal(2, harness.ScryLens.Requests.Count);
        await RevisitAsync(main); // nothing changed since
        Assert.Equal(2, harness.ScryLens.Requests.Count);
    }

    [Fact]
    public async Task ACardOnlyConsideredDoesNotRenewTheSuggestionsButRefreshDoes()
    {
        var (harness, main, _) = await LockedSolRingAsync();
        harness.Printings.Add(ThranDynamo, "TST", "1", new DateOnly(2025, 1, 1));
        main.SelectedSection = main.Suggested;
        await main.Suggested.Update;
        await main.Suggested.AddToConsideringCommand.ExecuteAsync(main.Suggested.Results[0]);

        await RevisitAsync(main);
        Assert.Single(harness.ScryLens.Requests);

        await main.Suggested.RefreshCommand.ExecuteAsync(null);
        Assert.Contains(ThranDynamo.OracleId, harness.ScryLens.Requests[^1].ExcludedOracleIds);
    }

    [Fact]
    public async Task AFailedSearchIsTriedAgainAtTheNextVisit()
    {
        var (harness, main, _) = await LockedSolRingAsync();
        harness.ScryLens.Failure = new InvalidOperationException("no network");
        main.SelectedSection = main.Suggested;
        await main.Suggested.Update;
        Assert.Equal("The search failed: no network", main.Suggested.StatusMessage);
        harness.ScryLens.Failure = null;

        await RevisitAsync(main);

        Assert.Single(main.Suggested.Results);
        Assert.Null(main.Suggested.StatusMessage);
    }

    [Fact]
    public async Task AnotherDeckDoesNotShowTheSuggestionsOfTheFirst()
    {
        var (harness, main, _) = await LockedSolRingAsync();
        var gate = harness.ScryLens.HoldNext();
        main.SelectedSection = main.Suggested;
        var late = main.Suggested.Update;

        await harness.Session.CreateDeckAsync("Another", Cards.Krenko, null);
        gate.SetResult();
        await late;

        Assert.Empty(main.Suggested.Results);
        Assert.False(main.Suggested.IsSearching);
    }

    // Suite: the view
    [Fact]
    public void TheButtonIsUnderFindSimilarKeepsTheLockAndBothTabsHaveATemplate()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));
        var button = view.Descendants(Presentation + "Button").Single(element => (string?)element.Attribute("Command") == "{Binding FindWithScryLensCommand}");
        Assert.Equal("ScryLens by Herz", (string?)button.Attribute("Content"));
        Assert.Equal("{Binding FindSimilarCommand}", (string?)button.ElementsBeforeSelf(Presentation + "Button").Last().Attribute("Command"));
        Assert.Contains("ScryLensButton", System.IO.File.ReadAllText(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml.cs")));
        foreach (var name in new[] { "ScryLensTemplate", "SuggestedTemplate" })
        {
            Assert.Single(view.Descendants(), element => element.Name.LocalName == "SectionTemplateSelector." + name);
        }
    }

    private static Task RevisitAsync(MainWindowViewModel main)
    {
        main.SelectedSection = main.Notes;
        main.SelectedSection = main.Suggested;
        return main.Suggested.Update;
    }

    private static async Task<(UiHarness Harness, MainWindowViewModel Main, DeckCardEntry SolRing)> LockedSolRingAsync()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.ScryLens.Found = [new SimilarCard(ThranDynamo, 1, ["Mana rock"])];
        harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));
        DeckZonesViewModelTests.Add(harness, SolRing);
        var entry = DeckZonesViewModelTests.Entries(main, DeckZone.Mainboard).Single();
        await main.LockEntryCommand.ExecuteAsync(entry);
        return (harness, main, entry);
    }
}
