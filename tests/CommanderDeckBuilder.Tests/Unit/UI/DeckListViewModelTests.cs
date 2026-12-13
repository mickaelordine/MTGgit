using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

public sealed class DeckListViewModelTests
{
    [Fact]
    public void DefaultGroupsExposeCardCategories()
    {
        var deck = CreateDeck();
        deck.AddCard("Bear", "printing-bear", DeckZone.Mainboard, oracleCard: new OracleCard("Bear", "Creature", ColorIdentity.Parse("C")));
        deck.AddCard("Bolt", "printing-bolt", DeckZone.Mainboard, oracleCard: new OracleCard("Bolt", "Instant", ColorIdentity.Parse("C")));

        var viewModel = new DeckListViewModel(deck);

        Assert.Contains(viewModel.Groups, group => group.Name == "Creature");
        Assert.Contains(viewModel.Groups, group => group.Name == "Instant");
    }

    [Fact]
    public void EnablingTagsRegroupsByTag()
    {
        var deck = CreateDeck();
        deck.AddCard("Card", "printing", DeckZone.Mainboard, ["#Ramp"], oracleCard: new OracleCard("Card", "Artifact", ColorIdentity.Parse("C")));
        var viewModel = new DeckListViewModel(deck);

        viewModel.TagsEnabled = true;

        Assert.Contains(viewModel.Groups, group => group.Name == "#ramp");
    }

    [Fact]
    public void TogglingTagsRaisesGroupsCollectionChanged()
    {
        var deck = CreateDeck();
        deck.AddCard("Card", "printing", DeckZone.Mainboard, ["#Ramp"], oracleCard: new OracleCard("Card", "Artifact", ColorIdentity.Parse("C")));
        var viewModel = new DeckListViewModel(deck);
        var raised = false;
        viewModel.Groups.CollectionChanged += (_, _) => raised = true;

        viewModel.TagsEnabled = true;

        Assert.True(raised);
    }

    // Suite: group by tag in every zone, each on its own (round 14; was "never in the Sideboard", #21 slice 18)
    [Fact]
    public void TheSideboardGroupsByTagWhenAsked()
    {
        var deck = CreateDeck();
        deck.AddCard("Card", "printing", DeckZone.Sideboard, ["#Ramp"], oracleCard: new OracleCard("Card", "Artifact", ColorIdentity.Parse("C")));
        var viewModel = new DeckListViewModel(deck, DeckZone.Sideboard);

        viewModel.TagsEnabled = true;

        Assert.Equal(["#ramp"], viewModel.Groups.Select(group => group.Name));
    }

    [Fact]
    public async Task TheGroupByTagToggleIsOfferedOnEveryZone()
    {
        var (_, main) = await DeckZonesViewModelTests.OpenDeckAsync();

        Assert.All(main.Zones.Tabs, tab =>
        {
            main.Zones.SelectedTab = tab;
            Assert.True(main.Zones.CanGroupByTag);
        });
    }

    private static Deck CreateDeck()
    {
        return Deck.Create(
            new DeckCommander(
                "Test Commander",
                ColorIdentity.Parse("W,U"),
                DeckCommanderMechanic.Primary));
    }
}
