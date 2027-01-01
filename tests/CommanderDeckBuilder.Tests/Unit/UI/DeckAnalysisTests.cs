using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The Analysis section: bracket, roles, gaps, tags and combos of the open deck (ScryLens, slice 8).
public sealed class DeckAnalysisTests
{
    private static readonly CardSearchResult KikiJiki = Cards.Card("Kiki-Jiki, Mirror Breaker", "", "Creature");
    private static readonly DeckGap Ramp = new("Light on ramp", "medium", "Only 1.", new ScryLensSearch { Tags = ["ramp"] });
    private static readonly DeckCombo Combo = new(["A", "B"], "Infinite mana", 9, false, new Uri("https://commanderspellbook.com/combo/1-2/"));

    [Fact]
    public async Task ItFollowsSuggestedAndAsksWhenOpened()
    {
        var (harness, main) = await OpenDeckAsync();
        Assert.Same(main.Analysis, main.Sections[main.Sections.IndexOf(main.Suggested) + 1]);
        Assert.Empty(harness.ScryLens.Analyzed);

        main.SelectedSection = main.Analysis;
        await main.Analysis.Update;

        Assert.Equal(harness.Session.Deck!.Commanders.Select(commander => commander.Name), Assert.Single(harness.ScryLens.Analyzed).Commanders);
        Assert.Same(harness.ScryLens.Analysis, main.Analysis.Analysis);
        Assert.Equal("Kiki-Jiki, Mirror Breaker", Assert.Single(main.Analysis.Results).Card.Name);
    }

    [Fact]
    public async Task AGapOrATagOpensItsSearchInSuggested()
    {
        var (harness, main) = await OpenDeckAsync();
        main.SelectedSection = main.Analysis;
        await main.Analysis.Update;

        main.Analysis.FindForGapCommand.Execute(Ramp);
        await main.Suggested.Update;
        Assert.Same(main.Suggested, main.SelectedSection);
        Assert.Equal("otag:ramp", main.Suggested.SearchText);
        Assert.Equal(["ramp"], Assert.Single(harness.ScryLens.Requests).Search.Tags);

        main.Analysis.FindTagCommand.Execute(new ScryLensTag("draw-engine", 3, ""));
        await main.Suggested.Update;
        Assert.Equal("otag:draw-engine", main.Suggested.SearchText);
        Assert.Equal(2, harness.ScryLens.Requests.Count);
    }

    [Fact]
    public async Task ACardThatCompletesAComboCanBeAdded()
    {
        var (harness, main) = await OpenDeckAsync();
        harness.Printings.Add(KikiJiki, "TST", "1", new DateOnly(2025, 1, 1));
        main.SelectedSection = main.Analysis;
        await main.Analysis.Update;

        await main.Analysis.AddToMainboardCommand.ExecuteAsync(main.Analysis.Results[0]);

        Assert.Contains(harness.Session.Deck!.Entries, entry => entry.CardName == KikiJiki.Name && entry.Zone == DeckZone.Mainboard);
        Assert.Equal("✓ Mainboard", main.Analysis.Results[0].AddedTo);
    }

    [Fact]
    public async Task AComboOpensItsPage()
    {
        var (harness, main) = await OpenDeckAsync();

        main.Analysis.OpenComboCommand.Execute(Combo);

        Assert.Equal([Combo.Address!], harness.Browser.Opened);
    }

    [Fact]
    public async Task AFailureIsExplainedAndAnotherDeckEmptiesIt()
    {
        var (harness, main) = await OpenDeckAsync();
        main.SelectedSection = main.Analysis;
        await main.Analysis.Update;
        harness.ScryLens.Failure = new InvalidOperationException("trap");
        await main.Analysis.RefreshCommand.ExecuteAsync(null);
        Assert.Equal("The search failed: trap", main.Analysis.StatusMessage);
        Assert.Null(main.Analysis.Analysis);

        harness.ScryLens.Failure = null;
        await main.Analysis.RefreshCommand.ExecuteAsync(null);
        Assert.NotNull(main.Analysis.Analysis);
        await harness.Session.CreateDeckAsync("Another", Cards.Krenko, null);
        Assert.Null(main.Analysis.Analysis);
    }

    [Theory]
    [InlineData(3, 8, "3 / 8", true)]
    [InlineData(8, 8, "8 / 8", false)]
    [InlineData(2, null, "2", false)]
    public void ARoleIsComparedWithTheUsualNumber(int cards, int? usual, string text, bool isLow)
    {
        var role = new DeckRole("Ramp", usual, Enumerable.Repeat("X", cards).ToArray());

        Assert.Equal((text, isLow), (role.CountText, role.IsLow));
    }

    [Theory]
    [InlineData(41796, false, "Played in 41,796 decks")]
    [InlineData(65535, true, "Played in more than 65,000 decks · has prerequisites")] // the data counts no further
    public void AComboTellsHowMuchItIsPlayed(int popularity, bool hasPrerequisites, string text) =>
        Assert.Equal(text, (Combo with { Popularity = popularity, HasPrerequisites = hasPrerequisites }).DetailsText);

    [Fact]
    public void TheSectionHasATemplate() =>
        Assert.Single(XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml")).Descendants(), element => element.Name.LocalName == "SectionTemplateSelector.AnalysisTemplate");

    private static async Task<(UiHarness Harness, MainWindowViewModel Main)> OpenDeckAsync()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.ScryLens.Analysis = new DeckAnalysis(new DeckBracket(3, "Bracket 3 — Clash", []), [], [], [Ramp], [], new DeckCombos(1, 0, [Combo], []),
            [new SimilarCard(KikiJiki, 0, ["With A: Infinite mana"])], "2026-12-31");
        return (harness, main);
    }
}
