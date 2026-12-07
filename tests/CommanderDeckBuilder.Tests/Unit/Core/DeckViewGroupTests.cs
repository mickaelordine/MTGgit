using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief A deck group tells how many cards it holds, which tag it stands for and whether it is the lands (round 5, R1/R5/R6).
public sealed class DeckViewGroupTests
{
    private static readonly OracleCard Forest = new("Forest", "Basic Land — Forest", ColorIdentity.Parse("C"));
    private static readonly OracleCard Signet = new("Signet", "Artifact", ColorIdentity.Parse("C"));
    private static readonly OracleCard Cultivate = new("Cultivate", "Sorcery", ColorIdentity.Parse("C"));

    [Fact]
    public void AGroupCountsItsCopies()
    {
        var deck = NewDeck();
        deck.AddCard("Forest", "printing-forest", DeckZone.Mainboard, oracleCard: Forest);
        deck.AddCopies("printing-forest", 9, DeckZone.Mainboard);
        deck.AddCard("Signet", "printing-signet", DeckZone.Mainboard, oracleCard: Signet);

        var groups = new DeckViewProjection().GetGroups(deck, tagsEnabled: false);

        Assert.Equal([("Commander", 1), ("Artifact", 1), ("Land", 10)], groups.Select(group => (group.Name, group.CardCount)));
    }

    [Fact]
    public void ACardWithTwoTagsCountsInBothTagGroups()
    {
        var deck = NewDeck();
        deck.AddCard("Signet", "printing-signet", DeckZone.Mainboard, ["#Ramp", "#Mana"], oracleCard: Signet);

        var groups = new DeckViewProjection().GetGroups(deck, tagsEnabled: true);

        Assert.Equal([("Commander", 1), ("#mana", 1), ("#ramp", 1)], groups.Select(group => (group.Name, group.CardCount)));
    }

    [Fact]
    public void OnlyTagGroupsStandForATag()
    {
        var deck = NewDeck();
        deck.AddCard("Signet", "printing-signet", DeckZone.Mainboard, ["#Ramp"], oracleCard: Signet);
        deck.AddCard("Cultivate", "printing-cultivate", DeckZone.Mainboard, oracleCard: Cultivate);

        var tagged = new DeckViewProjection().GetGroups(deck, tagsEnabled: true);
        var byType = new DeckViewProjection().GetGroups(deck, tagsEnabled: false);

        Assert.Equal([("Commander", null), ("#ramp", "#ramp"), ("Untagged: Sorcery", null)], tagged.Select(group => (group.Name, group.Tag)));
        Assert.All(byType, group => Assert.Null(group.Tag));
    }

    [Fact]
    public void TheLandGroupsAreMarkedInBothGroupings()
    {
        var deck = NewDeck();
        deck.AddCard("Forest", "printing-forest", DeckZone.Mainboard, oracleCard: Forest);
        deck.AddCard("Cultivate", "printing-cultivate", DeckZone.Mainboard, oracleCard: Cultivate);

        var tagged = new DeckViewProjection().GetGroups(deck, tagsEnabled: true);
        var byType = new DeckViewProjection().GetGroups(deck, tagsEnabled: false);

        Assert.Equal(["Untagged: Land"], tagged.Where(group => group.IsLand).Select(group => group.Name));
        Assert.Equal(["Land"], byType.Where(group => group.IsLand).Select(group => group.Name));
    }

    [Fact]
    public void ATagGroupIsTitledWithTheTagNameWithoutItsPrefix()
    {
        var deck = NewDeck();
        deck.AddCard("Signet", "printing-signet", DeckZone.Mainboard, ["#Ramp", "#!Staples"], oracleCard: Signet);

        var groups = new DeckViewProjection().GetGroups(deck, tagsEnabled: true);

        Assert.Equal([("#!staples", "staples"), ("#ramp", "ramp")],
            groups.Where(group => group.Tag is not null).Select(group => (group.Name, group.Title)));
    }

    [Fact]
    public void TypeUntaggedAndCommanderGroupsAreTitledWithTheirName()
    {
        var deck = NewDeck();
        deck.AddCard("Forest", "printing-forest", DeckZone.Mainboard, oracleCard: Forest);

        var byType = new DeckViewProjection().GetGroups(deck, tagsEnabled: false);
        var byTag = new DeckViewProjection().GetGroups(deck, tagsEnabled: true);

        Assert.Equal(["Commander", "Land"], byType.Select(group => group.Title));
        Assert.Equal(["Commander", "Untagged: Land"], byTag.Select(group => group.Title));
    }

    private static Deck NewDeck()
    {
        var deck = Deck.Create(new DeckCommander("Omnath", ColorIdentity.Parse("G")));
        deck.AddCard("Omnath", "printing-omnath", DeckZone.Commander, oracleCard: new OracleCard("Omnath", "Legendary Creature", ColorIdentity.Parse("G")));
        return deck;
    }
}
