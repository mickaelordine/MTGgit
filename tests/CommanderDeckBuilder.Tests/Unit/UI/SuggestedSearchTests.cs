using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The ScryLens search of the Suggested section: text, filter controls and tags (ScryLens, slice 7).
public sealed class SuggestedSearchTests
{
    private static readonly CardSearchResult ThranDynamo = Cards.Card("Thran Dynamo", "", "Artifact") with { ManaValue = 4 };

    // Suite: searching
    [Fact]
    public async Task TheTypedSearchIsAskedForTheOpenDeck()
    {
        var (harness, suggested) = await OpenAsync();
        suggested.SearchText = "t:artifact mana rock";
        Assert.Single(harness.ScryLens.Requests); // only typed

        await suggested.RefreshCommand.ExecuteAsync(null);

        var request = harness.ScryLens.Requests[^1];
        Assert.Equal(("artifact", "mana rock"), (request.Search.Type, request.Search.Concept));
        Assert.Equal(harness.Session.Deck!.Commanders.Select(commander => commander.Name), request.Commanders);
    }

    [Fact]
    public async Task AnEmptyAnswerAndWrongOperatorsAreExplained()
    {
        var (harness, suggested) = await OpenAsync();
        suggested.SearchText = "draw edhrec:commander";
        await suggested.RefreshCommand.ExecuteAsync(null);
        Assert.Equal("Not understood, so ignored: edhrec:commander", suggested.StatusMessage);

        harness.ScryLens.Found = [];
        suggested.SearchText = "draw";
        await suggested.RefreshCommand.ExecuteAsync(null);
        Assert.Equal("No card matches this search.", suggested.StatusMessage);
    }

    [Fact]
    public async Task MoreCardsAreShownWhenTheListIsFull()
    {
        var (harness, suggested) = await OpenAsync();
        Assert.False(suggested.CanShowMore);
        harness.ScryLens.Found = Enumerable.Range(0, 60).Select(number => new SimilarCard(Cards.Card($"Card {number}", "", "Artifact"), 1, [])).ToArray();
        await suggested.RefreshCommand.ExecuteAsync(null);
        Assert.True(suggested.CanShowMore);

        await suggested.ShowMoreCommand.ExecuteAsync(null);
        Assert.Equal(120, harness.ScryLens.Requests[^1].Limit);
        Assert.False(suggested.CanShowMore);

        await suggested.RefreshCommand.ExecuteAsync(null);
        Assert.Equal(60, harness.ScryLens.Requests[^1].Limit);
    }

    [Fact]
    public async Task AnotherDeckStartsWithAnEmptySearch()
    {
        var (harness, suggested) = await OpenAsync();
        suggested.SearchText = "draw";

        await harness.Session.CreateDeckAsync("Another", Cards.Krenko, null);

        Assert.Equal(string.Empty, suggested.SearchText);
    }

    // Suite: the filter controls edit the text and search
    [Fact]
    public async Task TheControlsShowTheTextAndEditIt()
    {
        var (harness, suggested) = await OpenAsync();
        suggested.SearchText = "draw t:creature mv<=3";
        Assert.Equal(("creature", "3", string.Empty), (suggested.TypeFilter, suggested.ManaValueFilter, suggested.PriceFilter));

        suggested.TypeFilter = "artifact";
        suggested.ManaValueFilter = string.Empty;
        suggested.PriceFilter = "5";
        suggested.NoGameChangers = true;
        suggested.NoTwoCardCombos = true;
        suggested.NewOnly = true;
        suggested.IncludesLands = true;
        suggested.UsesDeck = false;
        suggested.Order = ScryLensOrder.Newest;
        await suggested.Update;

        Assert.Equal("t:artifact eur<=5 include:lands is:firstprint -is:gamechanger -is:combo deck:off sort:newest draw", suggested.SearchText);
        Assert.Equal(ScryLensOrder.Newest, harness.ScryLens.Requests[^1].Search.Order);
    }

    [Fact]
    public async Task AControlLeftAsItIsDoesNotSearch()
    {
        var (harness, suggested) = await OpenAsync();
        suggested.SearchText = "t:goblin"; // not among the choices: the list box writes null back
        suggested.TypeFilter = null;
        suggested.NoGameChangers = false;

        Assert.Equal("t:goblin", suggested.SearchText);
        Assert.Single(harness.ScryLens.Requests);
    }

    // Suite: tags while typing
    [Theory]
    [InlineData("otag:draw", "draw", "otag:draw-engine")]
    [InlineData("t:creature -otag:draw", "draw", "t:creature -otag:draw-engine")]
    [InlineData("mv<=3 draw eng", "draw-eng", "mv<=3 otag:draw-engine")]
    public async Task TheTagsOfTheLastWordsAreOfferedAndReplaceThem(string typed, string asked, string result)
    {
        var (harness, suggested) = await OpenAsync();
        harness.ScryLens.Tags = [new ScryLensTag("draw-engine", 1234, "Draws again and again")];

        suggested.SearchText = typed;
        await suggested.TagUpdate;
        Assert.Equal(asked, harness.ScryLens.TagTexts[^1]);
        await suggested.PickTagCommand.ExecuteAsync(Assert.Single(suggested.TagMatches));

        Assert.Equal(result, suggested.SearchText);
        Assert.Empty(suggested.TagMatches);
        Assert.Contains("draw-engine", harness.ScryLens.Requests[^1].Search.Tags.Concat(harness.ScryLens.Requests[^1].Search.NotTags));
    }

    [Theory]
    [InlineData("")]
    [InlineData("dr")]
    [InlineData("draw t:creature")]
    public async Task OtherTextsOfferNoTag(string typed)
    {
        var (harness, suggested) = await OpenAsync();
        harness.ScryLens.Tags = [new ScryLensTag("draw-engine", 1234, "")];

        suggested.SearchText = "otag:draw";
        suggested.SearchText = typed;
        await suggested.TagUpdate;

        Assert.Empty(suggested.TagMatches);
    }

    // Suite: what is shown
    [Fact]
    public void ARowTellsPriceGameChangerAndCombos()
    {
        var row = new SimilarCardRow(new SimilarCard(ThranDynamo, 0, [])
        {
            Facts = new ScryLensFacts(new CardPrice(1.2m, 1.5m), true, true, true, ["Basalt Monolith"]),
        });

        Assert.Equal("Artifact  ·  MV 4  ·  €1.20 · $1.50  ·  Game Changer  ·  New  ·  Rare gem", row.DetailsText);
        Assert.Equal("⚠ Two-card combo with Basalt Monolith", row.ComboText);
        Assert.Equal(string.Empty, row.ScoreText);
        Assert.Null(new SimilarCardRow(new SimilarCard(ThranDynamo, 1, [])).ComboText);
    }

    [Fact]
    public void TheViewHasTheSearchBoxAndEveryControl()
    {
        var template = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"))
            .Descendants().Single(element => element.Name.LocalName == "SectionTemplateSelector.SuggestedTemplate").ToString();

        foreach (var binding in new[] { "SearchText, UpdateSourceTrigger=PropertyChanged", "TypeFilter", "ManaValueFilter", "PriceFilter", "Order", "NoGameChangers", "NoTwoCardCombos", "NewOnly", "IncludesLands", "UsesDeck", "TagMatches", "ShowMoreCommand" })
        {
            Assert.Contains("{Binding " + binding, template);
        }
    }

    private static async Task<(UiHarness Harness, SuggestedCardsViewModel Suggested)> OpenAsync()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.ScryLens.Found = [new SimilarCard(ThranDynamo, 1, ["Mana rock"])];
        main.SelectedSection = main.Suggested;
        await main.Suggested.Update;
        return (harness, main.Suggested);
    }
}
