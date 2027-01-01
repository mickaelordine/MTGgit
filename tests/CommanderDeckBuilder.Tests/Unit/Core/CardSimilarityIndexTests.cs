using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief The cards whose text does the same as a chosen card's (similar cards, slice 2).
public sealed class CardSimilarityIndexTests
{
    private static readonly CardSearchCandidate[] Catalog =
    [
        Card("Blood Artist", "B", "Whenever Blood Artist or another creature dies, target player loses 1 life and you gain 1 life."),
        Card("Zulaport Cutthroat", "B", "Whenever Zulaport Cutthroat or another creature you control dies, each opponent loses 1 life and you gain 1 life."),
        Card("Cruel Celebrant", "B,W", "Whenever Cruel Celebrant or another creature or planeswalker you control dies, each opponent loses 1 life and you gain 1 life."),
        Card("Grim Haruspex", "B", "Whenever another nontoken creature you control dies, draw a card."),
        Card("Divination", "U", "Draw two cards.", "Sorcery", 3),
        Card("Murder", "B", "Destroy target creature.", "Instant", 3),
        Card("Banned Artist", "B", "Whenever Banned Artist or another creature dies, target player loses 1 life and you gain 1 life.") with { CommanderLegality = "banned" },
        Card("Grizzly Bears", "G", null),
    ];

    [Fact]
    public void TheClosestTextsComeFirstAndUnrelatedCardsAreLeftOut()
    {
        var similar = Find("Blood Artist", "B,W")!;

        Assert.Equal(["Zulaport Cutthroat", "Cruel Celebrant", "Grim Haruspex"], similar.Cards.Select(card => card.Card.Name));
        Assert.Equal(similar.Cards.Select(card => card.Score).OrderDescending(), similar.Cards.Select(card => card.Score));
        Assert.All(similar.Cards, card => Assert.InRange(card.Score, 0, 1));
    }

    [Fact]
    public void EachCardTellsTheEffectsInCommon()
    {
        var similar = Find("Blood Artist", "B,W")!;

        Assert.Equal(["Death trigger", "Life loss", "Life gain"], similar.Effects);
        Assert.Equal(["Death trigger", "Life loss", "Life gain"], similar.Cards[0].SharedEffects);
        Assert.Equal(["Death trigger"], similar.Cards[2].SharedEffects);
    }

    [Fact]
    public void CardsOutsideTheCommandersIdentityAreLeftOut() =>
        Assert.Equal(["Zulaport Cutthroat", "Grim Haruspex"], Find("Blood Artist", "B")!.Cards.Select(card => card.Card.Name));

    [Fact]
    public void ExcludedCardsAreLeftOut() =>
        Assert.Equal(["Cruel Celebrant", "Grim Haruspex"],
            Find("Blood Artist", "B,W", excluded: ["id-Zulaport Cutthroat"])!.Cards.Select(card => card.Card.Name));

    [Fact]
    public void OnlyCardsWithEveryRequiredEffectAreKept()
    {
        Assert.Equal(["Zulaport Cutthroat", "Cruel Celebrant"], Find("Blood Artist", "B,W", required: ["Life gain", "Death trigger"])!.Cards.Select(card => card.Card.Name));
        Assert.Empty(Find("Blood Artist", "B,W", required: ["Counterspell"])!.Cards);
    }

    [Fact]
    public void TheLimitKeepsTheClosest() =>
        Assert.Equal("Zulaport Cutthroat", Assert.Single(Find("Blood Artist", "B,W", limit: 1)!.Cards).Card.Name);

    [Fact]
    public void ABannedCardStillFindsItsSimilarCards() => // it may sit in a deck, it is only never suggested
        Assert.Equal("Blood Artist", Find("Banned Artist", "B")!.Cards[0].Card.Name);

    [Fact]
    public void WithTheSameTextTheSameTypeAndManaValueComeFirst()
    {
        CardSearchCandidate[] catalog =
        [
            Card("Asked", "", "Draw two cards.", "Sorcery", 3), Card("Far", "", "Draw two cards.", "Artifact", 8),
            Card("Near", "", "Draw two cards.", "Sorcery", 3), Card("Other", "", "Flying"),
        ];

        Assert.Equal(["Near", "Far"], Find("Asked", "", catalog: catalog)!.Cards.Select(card => card.Card.Name));
    }

    [Fact]
    public void ACardWithoutTextHasNoSimilarCardsAndAnUnknownCardGivesNothing()
    {
        Assert.Empty(Find("Grizzly Bears", "G")!.Cards);
        Assert.Null(Find("Unknown", "G"));
    }

    [Fact]
    public void CardsWithTheSameTagsAreSimilarEvenInOtherWords()
    {
        CardSearchCandidate[] catalog =
        [
            Card("Altar", "", "Sacrifice a creature: Add {C}{C}."), Card("Gobbler", "", "Devour a friend: ~ grows."), Card("Rock", "", "{T}: Add {C}{C}."), Card("Other", "", "Flying"),
        ];
        var tags = new OracleTagIndex(
            [new OracleTag("1", "sacrifice-outlet", []), new OracleTag("2", "sacrifice-outlet-creature", ["1"]), new OracleTag("3", "only-here", [])],
            [("id-Altar", "2"), ("id-Gobbler", "2"), ("id-Altar", "3")]);

        var similar = Find("Altar", "", catalog: catalog, tags: tags)!;

        Assert.Equal("Gobbler", similar.Cards[0].Card.Name);
        Assert.Equal(["Sacrifice outlet", "Sacrifice outlet creature"], similar.Cards[0].SharedEffects); // the wider tag too
        // A tag no other card has filters nothing: it is not offered.
        Assert.Equal(["Mana", "Sacrifice outlet", "Sacrifice outlet creature"], similar.Effects.Order());
        Assert.Equal(["Gobbler"], Find("Altar", "", required: ["Sacrifice outlet creature"], catalog: catalog, tags: tags)!.Cards.Select(card => card.Card.Name));
    }

    [Fact]
    public void ACardWithoutTagsIsComparedByItsTextAsBefore()
    {
        var tags = new OracleTagIndex([new OracleTag("1", "removal", [])], [("id-Murder", "1"), ("id-Grizzly Bears", "1")]);

        Assert.Equal(Find("Blood Artist", "B,W")!.Cards.Select(card => (card.Card.Name, card.Score)),
            Find("Blood Artist", "B,W", tags: tags)!.Cards.Select(card => (card.Card.Name, card.Score)));
    }

    private static SimilarCards? Find(string name, string identity, string[]? excluded = null, string[]? required = null, int limit = 50, CardSearchCandidate[]? catalog = null, OracleTagIndex? tags = null) =>
        new CardSimilarityIndex(catalog ?? Catalog, tags).Find(new SimilarCardsRequest("id-" + name, ColorIdentity.Parse(identity))
        {
            ExcludedOracleIds = excluded ?? [],
            RequiredEffects = required ?? [],
            Limit = limit,
        });

    private static CardSearchCandidate Card(string name, string identity, string? text, string typeLine = "Creature — Human", decimal manaValue = 2) =>
        new("id-" + name, name, identity, false, name.ToLowerInvariant(), typeLine, text, "legal", manaValue);
}
