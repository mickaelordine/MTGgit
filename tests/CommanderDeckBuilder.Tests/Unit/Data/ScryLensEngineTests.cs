using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;

namespace CommanderDeckBuilder.Tests;

/// \brief The shipped engine with the shipped data, started once for every test (a couple of seconds).
public sealed class ScryLensEngineFixture : IDisposable
{
    public WasmScryLensEngine Engine { get; } = new(ScryLensAssets.Read());

    public void Dispose() => Engine.Dispose();
}

/// \brief What the real ScryLens engine answers, offline (ScryLens, slices 6-8).
public sealed class ScryLensEngineTests(ScryLensEngineFixture fixture) : IClassFixture<ScryLensEngineFixture>
{
    private const string Goblins = "Commander\n1 Krenko, Mob Boss\n\nDeck\n1 Goblin Matron\n1 Goblin Warchief\n1 Goblin Chieftain\n1 Purphoros, God of the Forge\n1 Skirk Prospector\n1 Shared Animosity\n30 Mountain";

    private readonly WasmScryLensEngine _engine = fixture.Engine;

    [Fact]
    public void TheModelSuggestsCardsForADeckAndSimilarToOneOfItsCards()
    {
        var suggested = _engine.Discover(new ScryLensQuery(Goblins, "R", 50));
        var similar = _engine.Discover(new ScryLensQuery(Goblins, "R", 200) { Like = ["Purphoros, God of the Forge"] });

        Assert.True(_engine.UsesModel);
        Assert.Contains(suggested, hit => hit.Name == "Impact Tremors");
        Assert.DoesNotContain(suggested, hit => hit.Name == "Goblin Matron");
        Assert.Contains(similar.Take(10), hit => hit.Name == "Impact Tremors" && hit.Groups.Contains("like"));
    }

    // Suite: search
    [Fact]
    public void TheExampleOfTheSiteFindsDrawEnginesInTheDeckColors()
    {
        // https://scrylens.agras.si/?tags=draw-engine&ci=BRG&nogc=1&nolands=1&deck=1
        const string korvold = "Commander\n1 Korvold, Fae-Cursed King\n\nDeck\n1 Mayhem Devil\n1 Viscera Seer\n1 Blood Artist\n1 Sol Ring";

        var hits = _engine.Discover(new ScryLensQuery(korvold, "BRG", 60) { Tags = ["draw-engine"], NoGc = true, ExcludeLands = true, StrictStructured = true });

        Assert.Equal(60, hits.Count);
        Assert.DoesNotContain(hits, hit => hit.GameChanger);
        Assert.All(hits, hit => Assert.True(hit.Score > 0));
    }

    [Fact]
    public void RulesTextPatternsAllHaveToMatch()
    {
        var hits = _engine.Discover(new ScryLensQuery(null, "R", 500) { OraclePatterns = ["goblin", "create (two|three)"], StrictStructured = true });
        var all = _engine.Discover(new ScryLensQuery(null, "R", 500));

        Assert.Contains(hits, hit => hit.Name == "Dragon Fodder");
        Assert.DoesNotContain(hits, hit => hit.Name == "Goblin Guide");
        Assert.Equal(500, all.Count); // the pattern does not last
        Assert.Throws<ScryLensException>(() => _engine.Discover(new ScryLensQuery(null, "R", 5) { OraclePatterns = ["(goblin"] }));
    }

    [Fact]
    public void CardsThatMakeATwoCardComboAreMarkedOrLeftOut()
    {
        const string deck = "Commander\n1 Heliod, Sun-Crowned\n\nDeck\n1 Sol Ring";
        var query = new ScryLensQuery(null, "W", 5) { ComboDeckText = deck, NameContains = "Walking Ballista" };

        Assert.Contains("Heliod, Sun-Crowned", Assert.Single(_engine.Discover(query)).ComboWith!);
        Assert.Empty(_engine.Discover(query with { ExcludeTwoCardCombos = true }));
    }

    [Fact]
    public void EveryFilterIsUnderstoodByTheEngine()
    {
        var search = ScryLensSearchText.Parse("draw t:creature -t:artifact mv>=1 mv<=6 usd<=90 eur>=0.01 c<=esper id<=ub r>=common -r:mythic pow>=0 pow<=9 tou>=1 otag:draw (otag:draw OR otag:ramp) -otag:tutor -o:\"enters tapped\" trigger:you date>=2000 -is:gamechanger");

        var hits = _engine.Discover(ScryLensQuery.For(new ScryLensRequest(["Yuriko, the Tiger's Shadow"], [("Ponder", 1)], ColorIdentity.Parse("U,B")) { Search = search }, 30));

        Assert.NotEmpty(hits);
    }

    [Fact]
    public void TagsAreFoundByNameOrDescription() => Assert.Contains(_engine.Tags("draw"), tag => tag is { Slug: "draw-engine", CardCount: > 100 });

    // Suite: analysis
    [Fact]
    public void ADeckIsAnalyzed()
    {
        var report = _engine.Analyze(Goblins);

        Assert.InRange(report.Bracket.Level, 2, 5);
        Assert.NotEmpty(report.Bracket.Reasons);
        Assert.Contains(report.Issues, issue => issue.Contains("Commander requires 100", StringComparison.Ordinal));
        Assert.Contains("Krenko, Mob Boss", report.Roles["token_producer"]);
        Assert.Contains(report.Gaps, gap => gap is { Id: "ramp", Query.Tags: ["ramp"] });
        Assert.NotEmpty(report.Tags);
    }

    [Fact]
    public void CompleteCombosAndCardsThatCompleteOneAreFound()
    {
        var combos = _engine.FindCombos("Commander\n1 Heliod, Sun-Crowned\n\nDeck\n1 Walking Ballista\n1 Sol Ring");

        var complete = Assert.Single(combos.Present, combo => combo.Cards.Count == 2);
        Assert.Equal(["Heliod, Sun-Crowned", "Walking Ballista"], complete.Cards.Order());
        Assert.StartsWith("https://commanderspellbook.com/combo/", complete.Address);
        Assert.NotEmpty(combos.OneCardAway);
        Assert.All(combos.OneCardAway, combo => Assert.Contains(combo.Missing!, combo.Cards));
    }
}
