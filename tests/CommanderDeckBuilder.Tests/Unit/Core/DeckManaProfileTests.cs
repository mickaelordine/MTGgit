using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Info section: color shares from the mana symbols, the curve per color and the tipping point (round 13, slice 2).
public sealed class DeckManaProfileTests
{
    private static readonly CardSearchResult Atraxa = Cards.Commander("Atraxa, Grand Unifier", "B,G,U,W", "Legendary Creature — Phyrexian Angel") with { ManaValue = 7 };
    private static readonly CardSearchResult Elves = Cards.Card("Llanowar Elves", "G", "Creature — Elf Druid") with { ManaValue = 1 };
    private static readonly CardSearchResult Counterspell = Cards.Card("Counterspell", "U", "Instant") with { ManaValue = 2 };
    private static readonly CardSearchResult Charm = Cards.Card("Simic Charm", "G,U", "Instant") with { ManaValue = 2 };
    private static readonly CardSearchResult Ring = Cards.Card("Sol Ring", "", "Artifact") with { ManaValue = 1 };
    private static readonly CardSearchResult Titan = Cards.Card("Primeval Titan", "G", "Creature — Giant") with { ManaValue = 6 };
    private static readonly CardSearchResult Emrakul = Cards.Card("Emrakul, the Aeons Torn", "", "Legendary Creature — Eldrazi") with { ManaValue = 15 };
    private static readonly CardSearchResult Forest = Cards.Card("Forest", "", "Basic Land — Forest") with { ManaValue = 0 };
    private static readonly CardSearchResult Pathway = Cards.Card("Barkchannel Pathway", "G,U", "Land // Land") with { ManaValue = 0 };
    private static readonly CardSearchResult Bolt = Cards.Card("Lightning Bolt", "R", "Instant") with { ManaValue = 1 };

    private static readonly Dictionary<string, string> Costs = new()
    {
        [Atraxa.OracleId] = "{3}{G}{W}{U}{B}",
        [Elves.OracleId] = "{G}",
        [Counterspell.OracleId] = "{U}{U}",
        [Charm.OracleId] = "{G}{U}",
        [Ring.OracleId] = "{1}",
        [Titan.OracleId] = "{4}{G}{G}",
        [Emrakul.OracleId] = "{15}",
        [Bolt.OracleId] = "{R}",
    };

    [Fact]
    public void ColorSharesComeFromThePipsOfTheMainboardAndTheCommanderTimesTheirCopies()
    {
        var profile = DeckManaProfile.Of(Setup(), Costs);

        // G: Atraxa 1 + Elves 1 + Charm 1 + Titan 2 = 5; U: 1 + 2 + 1 = 4; W 1; B 1 — 11 pips (Bolt is in the Sideboard).
        Assert.Equal([('W', 1.0), ('U', 4.0), ('B', 1.0), ('G', 5.0)], profile.ColorShares.Select(share => (share.Color, share.Pips)));
        Assert.Equal(5.0 / 11, profile.ColorShares.Single(share => share.Color == 'G').Share, 6);
    }

    [Fact]
    public void TheCurveCountsTheNonlandCardsOfTheMainboardPerManaValueAndColor()
    {
        var profile = DeckManaProfile.Of(Setup(), Costs);

        Assert.Equal(9, profile.Curve.Count);
        Assert.Equal([0, 2, 2, 0, 0, 0, 1, 0, 1], profile.Curve.Select(bucket => bucket.Cards));
        Assert.Equal(1, profile.Curve[1].Count('G'));
        Assert.Equal(1, profile.Curve[1].Count('C'));
        Assert.Equal((1, 2), (profile.Curve[2].Count('G'), profile.Curve[2].Count('U')));
        Assert.Equal(1, profile.Curve[8].Count('C'));
    }

    [Fact]
    public void TheTippingPointIsTheMedianManaValueOfTheNonlandCards()
    {
        // Nonland MVs: 1, 1, 2, 2, 6, 15: two of six at ≤1, four of six at ≤2.
        var profile = DeckManaProfile.Of(Setup(), Costs);

        Assert.Equal(2, profile.TippingPoint);
        Assert.Equal((1 + 1 + 2 + 2 + 6 + 15) / 6.0, profile.AverageManaValue, 6);
    }

    [Fact]
    public void TheLibraryIsTheMainboardAndItsLandsIncludeDoubleFacedLands()
    {
        var profile = DeckManaProfile.Of(Setup(), Costs);

        Assert.Equal((6 + 3 + 1, 4), (profile.LibrarySize, profile.Lands));
    }

    [Fact]
    public void AnEmptyDeckHasNoSharesAndATippingPointOfOne()
    {
        var deck = CommanderPairing.CreateDeck(Cards.Krenko, null);

        var profile = DeckManaProfile.Of(deck, new Dictionary<string, string>());

        Assert.Empty(profile.ColorShares);
        Assert.Equal((1, 0.0, 0, 0), (profile.TippingPoint, profile.AverageManaValue, profile.LibrarySize, profile.Lands));
    }

    [Fact]
    public void TheProductionCountsTheLandsThenTheOtherSourcesOfTheMainboardPerColor()
    {
        var produced = new Dictionary<string, string>
        {
            [Atraxa.OracleId] = "W", [Bolt.OracleId] = "R", // Commander zone and Sideboard: not counted
            [Elves.OracleId] = "G", [Ring.OracleId] = "C", [Forest.OracleId] = "G", [Pathway.OracleId] = "UG", [Emrakul.OracleId] = "C",
        };

        var production = ManaProduction.Of(Setup(), produced);

        Assert.Equal([('U', 1), ('G', 5), ('C', 2)], production.Select(line => (line.Color, line.Total)));
        Assert.Equal([4, 0, 1, 0, 0, 0, 0, 0, 0, 0], production.Single(line => line.Color == 'G').Sources);
        Assert.Equal([0, 0, 1, 0, 0, 0, 0, 0, 0, 1], production.Single(line => line.Color == 'C').Sources);
    }

    // ---- verification ----

    [Fact]
    public void TheTippingPointNeedsAtLeastHalfOfTheCards()
    {
        var deck = CommanderPairing.CreateDeck(Atraxa, null);
        Add(deck, Elves, DeckZone.Mainboard);
        Add(deck, Counterspell, DeckZone.Mainboard);
        Add(deck, Charm, DeckZone.Mainboard);
        Add(deck, Titan, DeckZone.Mainboard);
        Add(deck, Emrakul, DeckZone.Mainboard);

        // 1, 2, 2, 6, 15: 1 of 5 at ≤1, 3 of 5 at ≤2.
        Assert.Equal(2, DeckManaProfile.Of(deck, Costs).TippingPoint);
    }

    /// \brief Atraxa commands; Mainboard: Elves, Counterspell, Charm, Sol Ring, Titan, Emrakul, 3 Forest, Pathway; Sideboard: Bolt.
    private static Deck Setup()
    {
        var deck = CommanderPairing.CreateDeck(Atraxa, null);
        deck.AddCard(Atraxa.OracleId, "atraxa", DeckZone.Commander, oracleCard: OracleCard.From(Atraxa));
        foreach (var card in new[] { Elves, Counterspell, Charm, Ring, Titan, Emrakul, Pathway })
        {
            Add(deck, card, DeckZone.Mainboard);
        }

        Add(deck, Forest, DeckZone.Mainboard);
        deck.AddCopies("print-" + Forest.OracleId, 2, DeckZone.Mainboard);
        Add(deck, Bolt, DeckZone.Sideboard);
        return deck;
    }

    private static void Add(Deck deck, CardSearchResult card, DeckZone zone) =>
        deck.AddCard(card.OracleId, "print-" + card.OracleId, zone, oracleCard: OracleCard.From(card));
}
