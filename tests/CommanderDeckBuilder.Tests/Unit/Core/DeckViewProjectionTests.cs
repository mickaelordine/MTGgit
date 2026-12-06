using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

public sealed class DeckViewProjectionTests
{
    [Theory]
    [InlineData("Creature — Beast", "Creature")]
    [InlineData("Instant", "Instant")]
    [InlineData("Sorcery", "Sorcery")]
    [InlineData("Artifact", "Artifact")]
    [InlineData("Enchantment", "Enchantment")]
    [InlineData("Land", "Land")]
    [InlineData("Battle", "Battle")]
    [InlineData("Planeswalker", "Planeswalker")]
    [InlineData("", "Other")]
    public void MapsCardTypeToCategory(string typeLine, string category)
    {
        var entry = CreateEntry("Card", "printing", typeLine);

        Assert.Equal(category, new DeckViewProjection().GetCategory(entry));
    }

    [Fact]
    public void MultiTypeLineUsesDeterministicPriority()
    {
        var entry = CreateEntry("Card", "printing", "Artifact Creature");

        Assert.Equal("Creature", new DeckViewProjection().GetCategory(entry));
    }

    [Fact]
    public void EnchantmentCreatureIsCategorizedAsCreature()
    {
        var entry = CreateEntry("Card", "printing", "Enchantment Creature — God");

        Assert.Equal("Creature", new DeckViewProjection().GetCategory(entry));
    }

    [Fact]
    public void UnknownTypeLineFallsBackToOther()
    {
        var entry = CreateEntry("Card", "printing", "Scheme Phenomenon");

        Assert.Equal("Other", new DeckViewProjection().GetCategory(entry));
    }

    [Fact]
    public void TagsOffGroupsCardsByCategory()
    {
        var deck = CreateDeck();
        deck.AddCard("Bear", "printing-bear", DeckZone.Mainboard, oracleCard: new OracleCard("Bear", "Creature", ColorIdentity.Parse("C")));
        deck.AddCard("Bolt", "printing-bolt", DeckZone.Mainboard, oracleCard: new OracleCard("Bolt", "Instant", ColorIdentity.Parse("C")));

        var groups = new DeckViewProjection().GetGroups(deck, tagsEnabled: false);

        Assert.Contains(groups, group => group.Name == "Creature");
        Assert.Contains(groups, group => group.Name == "Instant");
    }

    [Fact]
    public void TagsOnGroupsTaggedCardsByTag()
    {
        var deck = CreateDeck();
        deck.AddCard("Card", "printing", DeckZone.Mainboard, ["#Ramp"], oracleCard: new OracleCard("Card", "Artifact", ColorIdentity.Parse("C")));

        var groups = new DeckViewProjection().GetGroups(deck, tagsEnabled: true);

        Assert.Contains(groups, group => group.Name == "#ramp");
    }

    [Fact]
    public void UntaggedCardsAreGroupedByCategoryUnderUntagged()
    {
        var deck = CreateDeck();
        deck.AddCard("Bear", "printing-bear", DeckZone.Mainboard, oracleCard: new OracleCard("Bear", "Creature", ColorIdentity.Parse("C")));

        var groups = new DeckViewProjection().GetGroups(deck, tagsEnabled: true);

        Assert.Contains(groups, group =>
            group.Name == "Untagged: Creature"
            && group.Entries.Count == 1);
    }

    [Fact]
    public void MultiTaggedCardAppearsInEveryTagGroup()
    {
        var deck = CreateDeck();
        deck.AddCard("Card", "printing", DeckZone.Mainboard, ["#Ramp", "#Wincon"], oracleCard: new OracleCard("Card", "Artifact", ColorIdentity.Parse("C")));

        var groups = new DeckViewProjection().GetGroups(deck, tagsEnabled: true);
        var ramp = Assert.Single(groups, group => group.Name == "#ramp");
        var wincon = Assert.Single(groups, group => group.Name == "#wincon");

        Assert.Single(ramp.Entries);
        Assert.Single(wincon.Entries);
    }

    [Fact]
    public void FilterByNormalizedTagReturnsOnlyMatches()
    {
        var deck = CreateDeck();
        deck.AddCard("Bear", "printing-bear", DeckZone.Mainboard, ["#Ramp"]);
        deck.AddCard("Bolt", "printing-bolt", DeckZone.Mainboard, ["#Draw"]);

        var entries = new DeckViewProjection().FilterByTag(deck, "  #  RAMP ");

        Assert.Single(entries);
    }

    [Fact]
    public void UnknownTagFilterReturnsNoCards()
    {
        var deck = CreateDeck();
        deck.AddCard("Bear", "printing-bear", DeckZone.Mainboard, ["#Ramp"]);

        Assert.Empty(new DeckViewProjection().FilterByTag(deck, "#Draw"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyDeckProducesNoGroups(bool tagsEnabled)
    {
        var deck = CreateDeck();

        Assert.Empty(new DeckViewProjection().GetGroups(deck, tagsEnabled));
    }

    [Fact]
    public void CategoryGroupsComeInDisplayOrderWhateverTheOrderCardsWereAdded()
    {
        var deck = CreateDeck();
        foreach (var type in new[] { "Land", "Instant", "Sorcery", "Tribal Kindred", "Enchantment", "Artifact", "Battle", "Planeswalker", "Creature" })
        {
            deck.AddCard(type, $"printing-{type}", DeckZone.Mainboard, oracleCard: new OracleCard(type, type, ColorIdentity.Parse("C")));
        }

        var groups = new DeckViewProjection().GetGroups(deck, tagsEnabled: false);

        Assert.Equal(
            ["Creature", "Planeswalker", "Battle", "Artifact", "Enchantment", "Sorcery", "Instant", "Land", "Other"],
            groups.Select(group => group.Name));
    }

    [Fact]
    public void TagGroupsComeByNameThenTheUntaggedGroupsInDisplayOrder()
    {
        var deck = CreateDeck();
        deck.AddCard("Forest", "printing-forest", DeckZone.Mainboard, oracleCard: new OracleCard("Forest", "Basic Land", ColorIdentity.Parse("C")));
        deck.AddCard("Bear", "printing-bear", DeckZone.Mainboard, oracleCard: new OracleCard("Bear", "Creature", ColorIdentity.Parse("C")));
        deck.AddCard("Signet", "printing-signet", DeckZone.Mainboard, ["#Ramp"], oracleCard: new OracleCard("Signet", "Artifact", ColorIdentity.Parse("C")));
        deck.AddCard("Draw", "printing-draw", DeckZone.Mainboard, ["#!Draw"], oracleCard: new OracleCard("Draw", "Sorcery", ColorIdentity.Parse("C")));

        var groups = new DeckViewProjection().GetGroups(deck, tagsEnabled: true);

        Assert.Equal(["#!draw", "#ramp", "Untagged: Creature", "Untagged: Land"], groups.Select(group => group.Name));
    }

    private static Deck CreateDeck()
    {
        return Deck.Create(
            new DeckCommander(
                "Test Commander",
                ColorIdentity.Parse("W,U"),
                DeckCommanderMechanic.Primary));
    }

    private static DeckCardEntry CreateEntry(string oracleId, string printingId, string typeLine)
    {
        return new DeckCardEntry(
            oracleId,
            printingId,
            1,
            DeckZone.Mainboard,
            oracleCard: new OracleCard(oracleId, typeLine, ColorIdentity.Parse("C")));
    }
}
