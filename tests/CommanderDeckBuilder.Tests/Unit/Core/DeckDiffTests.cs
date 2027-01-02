using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Canonical deck snapshots and the structural diff between two of them (#8).
public sealed class DeckDiffTests
{
    private static readonly OracleCard SolRing = new("Sol Ring", "Artifact", ColorIdentity.Parse(""));
    private static readonly OracleCard Island = new("Island", "Basic Land — Island", ColorIdentity.Parse("C"));
    private static readonly OracleCard Brainstorm = new("Brainstorm", "Instant", ColorIdentity.Parse("U"));

    private readonly DeckDiffService _diff = new();

    [Fact]
    public void TheSameDeckHasNoDiff()
    {
        var deck = BaseDeck();

        Assert.True(_diff.ComputeDiff(DeckSnapshot.Of(deck), DeckSnapshot.Of(deck)).IsEmpty);
    }

    [Fact]
    public void TheSnapshotIsCanonicalWhateverTheOrderOfChanges()
    {
        var first = NewDeck();
        first.AddCard("o-ring", "p-ring", DeckZone.Mainboard, ["#ramp", "#!staple"], SolRing);
        first.AddCard("o-island", "p-island", DeckZone.Mainboard, oracleCard: Island);
        var second = NewDeck();
        second.AddCard("o-island", "p-island", DeckZone.Mainboard, oracleCard: Island);
        second.AddCard("o-ring", "p-ring", DeckZone.Mainboard, ["#!staple", "#ramp"], SolRing);

        var snapshot = DeckSnapshot.Of(first);

        Assert.True(_diff.ComputeDiff(snapshot, DeckSnapshot.Of(second)).IsEmpty);
        Assert.Equal(["o-island", "o-ring"], snapshot.Entries.Select(entry => entry.OracleId));
        var ring = snapshot.Entries.Single(entry => entry.OracleId == "o-ring");
        Assert.Equal(("Sol Ring", "Artifact", "p-ring", DeckZone.Mainboard, 1), (ring.CardName, ring.TypeLine, ring.PrintingId, ring.Zone, ring.Quantity));
        Assert.Equal(["#!staple", "#ramp"], ring.Tags);
    }

    [Fact]
    public void AnAddedCardIsReportedWithItsZoneAndQuantity()
    {
        var before = BaseDeck();
        var after = BaseDeck();
        after.AddCard("o-brainstorm", "p-brainstorm", DeckZone.Considering, oracleCard: Brainstorm);
        after.IncrementCard("p-brainstorm");

        var diff = Diff(before, after);

        var added = Assert.Single(diff.AddedCards);
        Assert.Equal(("o-brainstorm", "Brainstorm", DeckZone.Considering, 2), (added.Card.OracleId, added.Card.Name, added.Zone, added.Quantity));
        Assert.Equal(1, diff.Count);
    }

    [Fact]
    public void ARemovedCardIsReported()
    {
        var before = BaseDeck();
        var after = BaseDeck();
        after.RemoveCard("p-ring");

        var removed = Assert.Single(Diff(before, after).RemovedCards);

        Assert.Equal(("Sol Ring", DeckZone.Mainboard, 1), (removed.Card.Name, removed.Zone, removed.Quantity));
    }

    [Fact]
    public void AChangedCardKnowsItsPrintingToBePreviewed()
    {
        var before = BaseDeck();
        var after = BaseDeck();
        after.RemoveCard("p-ring");
        after.AddCard("o-brainstorm", "p-brainstorm", DeckZone.Considering, oracleCard: Brainstorm);

        var diff = Diff(before, after);

        Assert.Equal("p-ring", Assert.Single(diff.RemovedCards).Card.PrintingId);
        Assert.Equal("p-brainstorm", Assert.Single(diff.AddedCards).Card.PrintingId);
    }

    [Fact]
    public void AQuantityChangeKeepsTheOldAndNewCounts()
    {
        var before = BaseDeck();
        var after = BaseDeck();
        after.AddCopies("p-island", 2);

        var diff = Diff(before, after);

        var change = Assert.Single(diff.QuantityChangedCards);
        Assert.Equal(("Island", DeckZone.Mainboard, 1, 3), (change.Card.Name, change.Zone, change.OldQuantity, change.NewQuantity));
        Assert.Equal(1, diff.Count);
    }

    [Fact]
    public void AMoveBetweenZonesIsAZoneMoveNotAnAddAndARemove()
    {
        var before = BaseDeck();
        var after = BaseDeck();
        after.MoveCard("p-ring", DeckZone.Considering);

        var diff = Diff(before, after);

        var move = Assert.Single(diff.ZoneMovedCards);
        Assert.Equal(("Sol Ring", DeckZone.Mainboard, DeckZone.Considering), (move.Card.Name, move.FromZone, move.ToZone));
        Assert.Equal(1, diff.Count);
    }

    [Fact]
    public void APrintingSwitchIsNotAChange()
    {
        var before = BaseDeck();
        before.AddCopies("p-island", 2);
        var after = BaseDeck();
        after.ChangePrinting("p-ring", "p-ring-lea");
        after.AddCard("o-island", "p-island-2", DeckZone.Mainboard, oracleCard: Island); // 3 Islands, in two printings
        after.IncrementCard("p-island");

        Assert.True(Diff(before, after).IsEmpty);
    }

    [Fact]
    public void AMoveWithAnotherPrintingIsOnlyAMove()
    {
        var before = BaseDeck();
        var after = BaseDeck();
        after.ChangePrinting("p-ring", "p-ring-lea");
        after.MoveCard("p-ring-lea", DeckZone.Sideboard);

        var diff = Diff(before, after);

        Assert.Equal(1, diff.Count);
        var move = Assert.Single(diff.ZoneMovedCards);
        Assert.Equal(("p-ring-lea", DeckZone.Mainboard, DeckZone.Sideboard, 1), (move.Card.PrintingId, move.FromZone, move.ToZone, move.Quantity));
    }

    [Fact]
    public void MovingSomeCopiesIsAMoveOfThoseCopies()
    {
        var before = BaseDeck();
        before.AddCopies("p-island", 2);
        var after = BaseDeck();
        after.IncrementCard("p-island");
        after.AddCard("o-island", "p-island", DeckZone.Considering, oracleCard: Island);

        var diff = Diff(before, after);

        Assert.Equal(1, diff.Count);
        var move = Assert.Single(diff.ZoneMovedCards);
        Assert.Equal((DeckZone.Mainboard, DeckZone.Considering, 1), (move.FromZone, move.ToZone, move.Quantity));
    }

    [Fact]
    public void CopiesThatDoNotArriveAnywhereAreRemoved()
    {
        var before = BaseDeck();
        before.AddCopies("p-island", 2);
        var after = BaseDeck();
        after.MoveCard("p-island", DeckZone.Sideboard);

        var diff = Diff(before, after);

        Assert.Equal(2, diff.Count);
        Assert.Equal(1, Assert.Single(diff.ZoneMovedCards).Quantity);
        var removed = Assert.Single(diff.RemovedCards);
        Assert.Equal((DeckZone.Mainboard, 2), (removed.Zone, removed.Quantity));
    }

    [Fact]
    public void TagChangesListTheAddedAndRemovedTags()
    {
        var before = BaseDeck();
        var after = BaseDeck();
        after.RemoveTag("p-ring", "#ramp");
        after.AddTag("p-ring", "#fast");

        var change = Assert.Single(Diff(before, after).TagsChangedCards);

        Assert.Equal("Sol Ring", change.Card.Name);
        Assert.Equal(["#fast"], change.AddedTags);
        Assert.Equal(["#ramp"], change.RemovedTags);
        Assert.Equal(DeckZone.Mainboard, change.Zone);
    }

    [Fact]
    public void OneCardCanMoveChangeQuantityAndTagsAtOnce()
    {
        var before = BaseDeck();
        var after = BaseDeck();
        after.MoveCard("p-island", DeckZone.Sideboard);
        after.IncrementCard("p-island");
        after.AddTag("p-island", "#land");

        var diff = Diff(before, after);

        Assert.Equal((1, 1, 1, 3), (diff.ZoneMovedCards.Count, diff.QuantityChangedCards.Count, diff.TagsChangedCards.Count, diff.Count));
        Assert.Equal(DeckZone.Sideboard, diff.QuantityChangedCards.Single().Zone);
    }

    [Fact]
    public void TwoPrintingsOfACardArePairedByPrinting()
    {
        var before = BaseDeck();
        before.AddCard("o-island", "p-island-2", DeckZone.Mainboard, oracleCard: Island);
        var after = BaseDeck();
        after.AddCard("o-island", "p-island-2", DeckZone.Mainboard, oracleCard: Island);
        after.MoveCard("p-island-2", DeckZone.Sideboard);

        var diff = Diff(before, after);

        Assert.Equal(1, diff.Count);
        Assert.Equal(DeckZone.Sideboard, Assert.Single(diff.ZoneMovedCards).ToZone);
    }

    [Fact]
    public void UndoingAChangeLeavesNoDiff()
    {
        var before = BaseDeck();
        var after = BaseDeck();
        after.AddCard("o-brainstorm", "p-brainstorm", DeckZone.Mainboard, oracleCard: Brainstorm);
        after.RemoveCard("p-brainstorm");
        after.MoveCard("p-ring", DeckZone.Sideboard);
        after.MoveCard("p-ring", DeckZone.Mainboard);

        Assert.True(Diff(before, after).IsEmpty);
    }

    private DeckDiffResult Diff(Deck before, Deck after) => _diff.ComputeDiff(DeckSnapshot.Of(before), DeckSnapshot.Of(after));

    private static Deck NewDeck() => Deck.Create(new DeckCommander("Talrand, Sky Summoner", ColorIdentity.Parse("U")));

    private static Deck BaseDeck()
    {
        var deck = NewDeck();
        deck.AddCard("o-ring", "p-ring", DeckZone.Mainboard, ["#ramp"], SolRing);
        deck.AddCard("o-island", "p-island", DeckZone.Mainboard, oracleCard: Island);
        return deck;
    }
}
