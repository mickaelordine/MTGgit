using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;

namespace CommanderDeckBuilder.Tests;

/// \brief How the engine's report on a deck becomes the analysis shown (ScryLens, slice 8).
public sealed class ScryLensAnalysisTests : IDisposable
{
    private static readonly ScryLensRequest Deck = new(["Krenko, Mob Boss"], [("Goblin Matron", 1)], ColorIdentity.Parse("R"));

    private readonly SearchStorageFixture _fixture = new();
    private readonly ReportEngine _engine = new();
    private readonly ScryLensService _service;

    public ScryLensAnalysisTests()
    {
        _fixture.Initialize();
        _fixture.InsertCard("o-kiki", "Kiki-Jiki, Mirror Breaker", "kiki-jiki, mirror breaker", "R", false, "Legendary Creature — Goblin Shaman", "text", "legal", 5);
        _service = new ScryLensService(_fixture.Paths, () => _engine);
    }

    public void Dispose()
    {
        _service.Dispose();
        _fixture.Dispose();
    }

    [Fact]
    public async Task TheReportIsToldInPlainWords()
    {
        _engine.Report = Report() with
        {
            Missing = ["Brand New Goblin"],
            Issues = ["deck has 2 cards (Commander requires 100)"],
            Roles = new Dictionary<string, IReadOnlyList<string>> { ["ramp"] = ["Sol Ring"], ["stack_counters"] = [], ["token_payoff"] = [], ["lifegain"] = ["A", "B"] },
            Tags = [new("repeatable-treasure", 4)],
        };

        var analysis = await _service.AnalyzeAsync(Deck);

        Assert.Equal(new DeckBracket(3, "Bracket 3 — Clash", ["1 Game Changer"]).Label, analysis.Bracket.Label);
        Assert.Equal(["Deck has 2 cards (Commander requires 100)", "ScryLens does not know Brand New Goblin: it may be newer than its data."], analysis.Issues);
        // A role with a usual number is always told, the others when the deck has them; counterspells only matter in blue.
        Assert.Equal([("Ramp", 1, 8), ("Card draw", 0, 8), ("Spot removal", 0, 6), ("Board wipes", 0, 3), ("Graveyard hate", 0, 2), ("Lifegain and drain", 2, null)],
            analysis.Roles.Select(role => (role.Name, role.Cards.Count, role.Usual)));
        Assert.Equal(new ScryLensTag("repeatable-treasure", 4, ""), Assert.Single(analysis.Tags));
        Assert.Equal("2026-12-31", analysis.DataDate);
    }

    [Fact]
    public async Task AGapComesWithTheSearchThatFillsIt()
    {
        _engine.Report = Report() with
        {
            Gaps =
            [
                new("ramp", "medium", "Only 1 ramp piece.", new(["ramp"], null, ["permanent"], 3, true, true)),
                new("graveyard_hate", "low", "None.", new(null, [["hate-graveyard", "sweeper-graveyard"]], null, 3, true, false)),
                new("game_changers_over_cap", "medium", "Too many.", null),
            ],
        };

        var gaps = (await _service.AnalyzeAsync(Deck)).Gaps;

        Assert.Equal(["Light on ramp", "Light on graveyard hate", "Many Game Changers"], gaps.Select(gap => gap.Title));
        Assert.Equal("t:permanent mv<=3 otag:ramp -is:gamechanger", ScryLensSearchText.Format(gaps[0].Search!));
        Assert.Equal("mv<=3 (otag:hate-graveyard OR otag:sweeper-graveyard) include:lands -is:gamechanger", ScryLensSearchText.Format(gaps[1].Search!));
        Assert.Null(gaps[2].Search);
    }

    [Fact]
    public async Task TheMostPlayedCombosComeFirst()
    {
        _engine.Combos = new("2026-12-31", 2, 1, 7,
            [Combo("A", "B") with { Popularity = 5 }, Combo("C", "D") with { Popularity = 90, HasPrerequisites = true }],
            [Combo("E", "F")],
            []);

        var combos = (await _service.AnalyzeAsync(Deck)).Combos;

        Assert.Equal(["C + D", "A + B"], combos.Complete.Select(combo => string.Join(" + ", combo.Cards)));
        Assert.Equal((new Uri("https://commanderspellbook.com/combo/1-2/"), "Infinite mana", true), (combos.Complete[0].Address, combos.Complete[0].Result, combos.Complete[0].HasPrerequisites));
        Assert.Equal("E", Assert.Single(combos.NeedMore).Cards[0]);
        Assert.Equal((2, 1), (combos.CompleteCount, combos.NeedMoreCount));
    }

    [Fact]
    public async Task ACardThatCompletesCombosIsListedOnceWithThem()
    {
        _engine.Combos = new("2026-12-31", 0, 0, 5,
            [],
            [],
            [
                Combo("Goblin Matron", "Not In The Catalog") with { Missing = "Not In The Catalog", Popularity = 999 },
                Combo("Goblin Matron", "Kiki-Jiki, Mirror Breaker") with { Missing = "Kiki-Jiki, Mirror Breaker", Popularity = 1 },
                Combo("Krenko, Mob Boss", "Kiki-Jiki, Mirror Breaker") with { Missing = "Kiki-Jiki, Mirror Breaker", Popularity = 9 },
                Combo("X", "Kiki-Jiki, Mirror Breaker") with { Missing = "Kiki-Jiki, Mirror Breaker" },
            ]);

        var completer = Assert.Single((await _service.AnalyzeAsync(Deck)).Completers);

        Assert.Equal("o-kiki", completer.Card.OracleId);
        Assert.Equal(["With Krenko, Mob Boss: Infinite mana", "With Goblin Matron: Infinite mana", "1 more combo"], completer.SharedEffects);
    }

    private static ScryLensReport Report() => new(new(3, "Bracket 3 — Clash", ["1 Game Changer"]), [], [], new Dictionary<string, IReadOnlyList<string>>(), [], []);

    private static ScryLensCombo Combo(params string[] cards) => new("https://commanderspellbook.com/combo/1-2/", cards, "Infinite mana", 0, false, null);

    private sealed class ReportEngine : IScryLensEngine
    {
        public ScryLensReport Report { get; set; } = ScryLensAnalysisTests.Report();

        public ScryLensCombos Combos { get; set; } = new("2026-12-31", 0, 0, 0, [], [], []);

        public IReadOnlyList<ScryLensHit> Discover(ScryLensQuery query) => [];

        public IReadOnlyList<ScryLensTag> Tags(string text) => [];

        ScryLensReport IScryLensEngine.Analyze(string deck) => Report;

        ScryLensCombos IScryLensEngine.FindCombos(string deck) => Combos;

        public void Dispose()
        {
        }
    }
}
