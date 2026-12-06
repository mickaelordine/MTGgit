using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief An entry is one printing in one zone: the same printing may sit in two zones, and copies count across zones (round 4, R3).
public sealed class SamePrintingInTwoZonesTests
{
    private static readonly OracleCard SolRing = new("Sol Ring", "Artifact", ColorIdentity.Parse(""));
    private static readonly OracleCard Mountain = new("Mountain", "Basic Land — Mountain", ColorIdentity.Parse(""));

    [Fact]
    public void TheSamePrintingInAnotherZoneIsASecondEntry()
    {
        var deck = DeckWithRingIn(DeckZone.Mainboard, DeckZone.Sideboard);

        Assert.Equal([(DeckZone.Mainboard, 1), (DeckZone.Sideboard, 1)], Ring(deck).Select(entry => (entry.Zone, entry.Quantity)));
    }

    [Fact]
    public void TheSamePrintingInTheSameZoneStillAddsACopy()
    {
        var deck = DeckWithRingIn(DeckZone.Mainboard, DeckZone.Mainboard);

        Assert.Equal(2, Assert.Single(Ring(deck)).Quantity);
    }

    [Fact]
    public void CopiesAreCountedAcrossZones()
    {
        var deck = DeckWithRingIn(DeckZone.Mainboard, DeckZone.Sideboard);
        deck.AddCard("o-mountain", "p-mountain", DeckZone.Mainboard, oracleCard: Mountain);
        deck.AddCard("o-mountain", "p-mountain", DeckZone.Considering, oracleCard: Mountain);

        Assert.All(Ring(deck), entry => Assert.True(entry.HasCopyLimitViolation));
        Assert.All(deck.Entries.Where(entry => entry.OracleId == "o-mountain"), entry => Assert.False(entry.HasCopyLimitViolation));
    }

    [Fact]
    public void TheZoneChoosesWhichEntryChanges()
    {
        var deck = DeckWithRingIn(DeckZone.Mainboard, DeckZone.Sideboard);

        deck.AddCopies("p-ring", 2, DeckZone.Sideboard);
        deck.AddTag("p-ring", "#ramp", DeckZone.Mainboard);
        deck.DecrementCard("p-ring", DeckZone.Sideboard);

        Assert.Equal([(DeckZone.Mainboard, 1, "#ramp"), (DeckZone.Sideboard, 2, "")],
            Ring(deck).Select(entry => (entry.Zone, entry.Quantity, string.Join(",", entry.Tags))));

        deck.RemoveTag("p-ring", "#ramp", DeckZone.Mainboard);
        deck.RemoveCard("p-ring", DeckZone.Sideboard);

        var left = Assert.Single(Ring(deck));
        Assert.Equal((DeckZone.Mainboard, 1), (left.Zone, left.Quantity));
        Assert.Empty(left.Tags);
    }

    [Fact]
    public void MovingOntoTheSamePrintingMergesTheTwoEntries()
    {
        var deck = DeckWithRingIn(DeckZone.Mainboard, DeckZone.Sideboard);
        deck.AddTag("p-ring", "#spare", DeckZone.Sideboard);

        deck.MoveCard("p-ring", DeckZone.Mainboard, DeckZone.Sideboard);

        var merged = Assert.Single(Ring(deck));
        Assert.Equal((DeckZone.Mainboard, 2), (merged.Zone, merged.Quantity));
        Assert.Equal(["#spare"], merged.Tags);
    }

    [Fact]
    public void SwitchingToAPrintingUsedInAnotherZoneKeepsTwoEntries()
    {
        var deck = DeckWithRingIn(DeckZone.Mainboard);
        deck.AddCard("o-ring", "p-ring-lea", DeckZone.Sideboard, oracleCard: SolRing);

        deck.ChangePrinting("p-ring-lea", "p-ring", DeckZone.Sideboard);

        Assert.Equal([(DeckZone.Mainboard, "p-ring"), (DeckZone.Sideboard, "p-ring")],
            Ring(deck).Select(entry => (entry.Zone, entry.SelectedPrintingScryfallId)));
    }

    [Fact]
    public void WithoutAZoneATwoZonePrintingIsRefused()
    {
        var deck = DeckWithRingIn(DeckZone.Mainboard, DeckZone.Sideboard);

        var error = Assert.Throws<InvalidOperationException>(() => deck.IncrementCard("p-ring"));

        Assert.Equal("Sol Ring uses this printing in more than one zone: say which zone.", error.Message);
    }

    private static Deck DeckWithRingIn(params DeckZone[] zones)
    {
        var deck = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));
        foreach (var zone in zones)
        {
            deck.AddCard("o-ring", "p-ring", zone, oracleCard: SolRing);
        }

        return deck;
    }

    private static IEnumerable<DeckCardEntry> Ring(Deck deck) =>
        deck.Entries.Where(entry => entry.OracleId == "o-ring").OrderBy(entry => entry.Zone);
}
