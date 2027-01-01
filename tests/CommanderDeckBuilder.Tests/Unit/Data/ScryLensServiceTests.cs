using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;

namespace CommanderDeckBuilder.Tests;

/// \brief What is asked to the ScryLens engine and how its answer becomes catalog cards (ScryLens, slice 4).
public sealed class ScryLensServiceTests
{
    private static readonly ScryLensRequest Deck = new(["Krenko, Mob Boss"], [("Goblin Matron", 1), ("Mountain", 30)], ColorIdentity.Parse("R"));

    [Fact]
    public async Task TheWholeDeckIsGivenToTheModel()
    {
        using var world = new World();

        await world.Service.RecommendAsync(Deck);

        var query = Assert.Single(world.Engine.Queries);
        Assert.Equal("Commander\n1 Krenko, Mob Boss\n\nDeck\n1 Goblin Matron\n30 Mountain", query.ForDeckText);
        Assert.Equal("R", query.Ci);
        Assert.Null(query.Like);
    }

    [Fact]
    public async Task TheSuggestionsAreCatalogCardsScoredAgainstTheBest()
    {
        using var world = new World();
        world.Engine.Hits = [Hit("Goblin Warchief", 0.05, "tribal-goblin", "cost-reducer"), Hit("Not In The Catalog", 0.04), Hit("Impact Tremors", 0.02)];

        var cards = (await world.Service.RecommendAsync(Deck))!;

        Assert.Equal([("o-warchief", 1.0), ("o-tremors", 0.4)], cards.Select(card => (card.Card.OracleId, Math.Round(card.Score, 6))));
        Assert.Equal(["Tribal goblin", "Cost reducer"], cards[0].SharedEffects);
        Assert.Equal("Enchantment", cards[1].Card.TypeLine);
    }

    [Fact]
    public async Task ExcludedIllegalAndOffColorCardsAreLeftOutAndTheLimitIsKept()
    {
        using var world = new World();
        world.Engine.Hits = [Hit("Banned Goblin", 0.09), Hit("Blue Goblin", 0.08), Hit("Goblin Warchief", 0.05), Hit("Impact Tremors", 0.02), Hit("Goblin Matron", 0.01)];

        var cards = (await world.Service.RecommendAsync(Deck with { ExcludedOracleIds = ["o-warchief"], Limit = 1 }))!;

        Assert.Equal("Impact Tremors", Assert.Single(cards).Card.Name);
    }

    [Fact]
    public async Task ForACardOnlyTheOnesSimilarToItAreKept()
    {
        using var world = new World();
        world.Engine.Hits = [Hit("Impact Tremors", 0.09) with { Groups = ["for_deck"] }, Hit("Goblin Warchief", 0.05) with { Groups = ["for_deck", "like"] }];

        var cards = (await world.Service.RecommendAsync(Deck with { SimilarToOracleId = "o-matron" }))!;

        Assert.Equal(["Goblin Matron"], Assert.Single(world.Engine.Queries).Like);
        Assert.Equal(("Goblin Warchief", 1.0), (Assert.Single(cards).Card.Name, cards[0].Score));
    }

    [Theory]
    [InlineData("o-matron", true)]
    [InlineData("o-mountain", false)]
    public async Task LandsAreOnlyLookedForWhenTheCardIsALand(string oracleId, bool excludeLands)
    {
        using var world = new World();

        await world.Service.RecommendAsync(Deck with { SimilarToOracleId = oracleId });

        Assert.Equal(excludeLands, Assert.Single(world.Engine.Queries).ExcludeLands);
    }

    [Fact]
    public async Task ASearchIsAskedInTheWordsOfTheEngine()
    {
        using var world = new World();

        await world.Service.RecommendAsync(Deck with
        {
            Search = ScryLensSearchText.Parse("otag:draw-engine (otag:a OR otag:b) -otag:c similar:\"Goblin Matron\" t:creature mv<=3 eur<=5 c=r date>=2025 -is:gamechanger -is:combo o:\"a.b\" o:/x|y/ sort:newest fast"),
        });

        var query = Assert.Single(world.Engine.Queries);
        Assert.Equal(("fast", "newest", "exact", "2025-01-01"), (query.Concept, query.Sort, query.ColorMode, query.ReleasedAfter));
        Assert.Equal(["draw-engine"], query.Tags);
        Assert.Equal(["a", "b"], Assert.Single(query.AnyTags!));
        Assert.Equal(["c"], query.NotTags);
        Assert.Equal(["Goblin Matron"], query.Like);
        Assert.Equal(["creature"], query.CardTypes);
        Assert.Equal((3m, 5m, "r"), (query.MvMax, query.EurMax, query.Colors));
        Assert.Equal([@"a\.b", "x|y"], query.OraclePatterns);
        Assert.True(query.NoGc && query.ExcludeTwoCardCombos && query.StrictStructured && query.IsRanked);
    }

    [Theory]
    [InlineData("", true, "rrf")]
    [InlineData("deck:off", false, "edhrec")] // nothing to rank by: the most played first
    [InlineData("deck:off draw", true, "rrf")]
    public async Task WithoutTheDeckTheCardsAreOnlyFiltered(string text, bool ranked, string sort)
    {
        using var world = new World();

        await world.Service.RecommendAsync(Deck with { Search = ScryLensSearchText.Parse(text) });

        var query = Assert.Single(world.Engine.Queries);
        Assert.Equal((ranked, sort), (query.IsRanked, query.Sort));
        Assert.Equal(text.Length == 0, query.ForDeckText is not null);
        Assert.NotNull(query.ComboDeckText);
    }

    [Fact]
    public async Task WhatTheEngineKnowsOfACardComesWithIt()
    {
        using var world = new World();
        world.Engine.Hits = [Hit("Goblin Warchief", 0.05) with { PriceEur = 1.2m, GameChanger = true, IsSleeper = true, ComboWith = ["Goblin Matron"] }, Hit("Impact Tremors", 0) with { Score = null }];

        var cards = (await world.Service.RecommendAsync(Deck))!;

        var facts = cards[0].Facts!;
        Assert.Equal((new CardPrice(1.2m, null), true, true, false), (facts.Price, facts.IsGameChanger, facts.IsRareGem, facts.IsNew));
        Assert.Equal(["Goblin Matron"], facts.ComboWith);
        Assert.Equal(0, cards[1].Score);
    }

    [Fact]
    public async Task AMistypedSimilarCardIsExplained()
    {
        using var world = new World();
        world.Engine.Failure = new ScryLensException("Seed card not found: 'Gobln'");

        await Assert.ThrowsAsync<ScryLensException>(() => world.Service.RecommendAsync(Deck with { Search = ScryLensSearchText.Parse("similar:Gobln") }));
    }

    [Fact]
    public async Task TagsThatStartWithTheTextComeFirst()
    {
        using var world = new World();
        world.Engine.AllTags = [new("removal", 900, "draw"), new("card-draw", 800, ""), new("draw-engine", 100, "")];

        var tags = await world.Service.FindTagsAsync("draw", 2);

        Assert.Equal(["draw-engine", "card-draw"], tags.Select(tag => tag.Slug));
    }

    [Fact]
    public async Task ACardNobodyKnowsGivesNothing()
    {
        using var world = new World();
        Assert.Null(await world.Service.RecommendAsync(Deck with { SimilarToOracleId = "o-unknown" }));

        world.Engine.Failure = new ScryLensException("Seed card not found: 'Goblin Matron'");
        Assert.Null(await world.Service.RecommendAsync(Deck with { SimilarToOracleId = "o-matron" }));
    }

    [Fact]
    public async Task TheEngineIsStartedOnceAndAgainAfterACrash()
    {
        using var world = new World();
        await world.Service.RecommendAsync(Deck);
        await world.Service.RecommendAsync(Deck);
        Assert.Equal(1, world.Starts);

        world.Engine.Failure = new InvalidOperationException("trap");
        await Assert.ThrowsAsync<InvalidOperationException>(() => world.Service.RecommendAsync(Deck));
        world.Engine.Failure = null;
        await world.Service.RecommendAsync(Deck);

        Assert.Equal(2, world.Starts);
        Assert.True(world.Engine.IsDisposed);
    }

    [Fact]
    public void TheShippedEngineRunsAndRefusesWrongData()
    {
        var error = Assert.Throws<ScryLensException>(() => new WasmScryLensEngine(new ScryLensData([1, 2, 3, 4, 5, 6, 7, 8], [], [])));

        Assert.Contains("SLPK", error.Message, StringComparison.Ordinal);
    }

    private static ScryLensHit Hit(string name, double score, params string[] tags) => new(name, score, ["for_deck"], tags);

    private sealed class FakeEngine : IScryLensEngine
    {
        public List<ScryLensQuery> Queries { get; } = [];

        public IReadOnlyList<ScryLensHit> Hits { get; set; } = [];

        public Exception? Failure { get; set; }

        public IReadOnlyList<ScryLensTag> AllTags { get; set; } = [];

        public IReadOnlyList<ScryLensTag> Tags(string text) => AllTags;

        public ScryLensReport Analyze(string deck) => throw new NotSupportedException();

        public ScryLensCombos FindCombos(string deck) => throw new NotSupportedException();

        public bool IsDisposed { get; private set; }

        public IReadOnlyList<ScryLensHit> Discover(ScryLensQuery query)
        {
            Queries.Add(query);
            return Failure is null ? Hits : throw Failure;
        }

        public void Dispose() => IsDisposed = true;
    }

    private sealed class World : IDisposable
    {
        private readonly SearchStorageFixture _fixture = new();

        public World()
        {
            _fixture.Initialize();
            Card("o-matron", "Goblin Matron", "Creature — Goblin");
            Card("o-mountain", "Mountain", "Basic Land — Mountain");
            Card("o-warchief", "Goblin Warchief", "Creature — Goblin");
            Card("o-tremors", "Impact Tremors", "Enchantment");
            Card("o-banned", "Banned Goblin", "Creature — Goblin", legality: "banned");
            Card("o-blue", "Blue Goblin", "Creature — Goblin", "U");
            Service = new ScryLensService(_fixture.Paths, () =>
            {
                Starts++;
                return Engine;
            });
        }

        public FakeEngine Engine { get; } = new();

        public ScryLensService Service { get; }

        public int Starts { get; private set; }

        public void Dispose()
        {
            Service.Dispose();
            _fixture.Dispose();
        }

        private void Card(string id, string name, string type, string identity = "R", string legality = "legal") =>
            _fixture.InsertCard(id, name, name.ToLowerInvariant(), identity, false, type, "text", legality, 2);
    }
}
