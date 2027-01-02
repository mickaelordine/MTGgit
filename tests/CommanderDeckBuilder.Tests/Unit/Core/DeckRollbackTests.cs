using CommanderDeckBuilder.Core;
using Microsoft.Extensions.Time.Testing;

namespace CommanderDeckBuilder.Tests;

/// \brief Rollbacks: restore a commit into the working copy, hard reset, single-card restore (#8 R5–R7).
public sealed class DeckRollbackTests
{
    private static readonly OracleCard SolRing = new("Sol Ring", "Artifact", ColorIdentity.Parse(""));
    private static readonly OracleCard Island = new("Island", "Basic Land — Island", ColorIdentity.Parse("C"));
    private static readonly OracleCard Bolt = new("Lightning Bolt", "Instant", ColorIdentity.Parse("R"));
    private static readonly Guid DeckId = Guid.Parse("d0000000-0000-0000-0000-000000000001");

    private readonly InMemoryDeckHistoryStore _store = new();
    private readonly DeckVersionControlService _service;
    private readonly Deck _deck;
    private readonly DeckCommit _first;
    private readonly DeckCommit _second;

    /// \brief History: #1 = Talrand + Island ×3 #land; #2 = #1 + Sol Ring; working copy = #2 then Island ×1.
    public DeckRollbackTests()
    {
        _service = new DeckVersionControlService(_store, new DeckDiffService(), new FakeTimeProvider());
        _deck = Deck.Create(new DeckCommander("Talrand, Sky Summoner", ColorIdentity.Parse("U")));
        _deck.AddCard("o-island", "p-island", DeckZone.Mainboard, ["#land"], Island);
        _deck.AddCopies("p-island", 2);
        _first = _service.InitializeAsync(DeckId, _deck).GetAwaiter().GetResult();
        _deck.AddCard("o-ring", "p-ring", DeckZone.Mainboard, oracleCard: SolRing);
        _second = _service.CommitChangesAsync(DeckId, _deck, "Add ramp").GetAwaiter().GetResult();
    }

    [Fact]
    public void ReplacingTheEntriesRebuildsTheDeckAndMarksItDirty()
    {
        var deck = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));
        deck.AddCard("o-ring", "p-ring", DeckZone.Mainboard, oracleCard: SolRing);
        deck.MarkAsClean();

        deck.ReplaceEntries([new DeckCardEntry("o-island", "p-island", 3, DeckZone.Sideboard, ["#land"], Island)]);

        var entry = Assert.Single(deck.Entries);
        Assert.Equal(("o-island", 3, DeckZone.Sideboard), (entry.OracleId, entry.Quantity, entry.Zone));
        Assert.True(deck.IsDirty);
    }

    [Fact]
    public void ReplacingTheEntriesWithTheSameStateIsNoChange()
    {
        var deck = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));
        deck.AddCard("o-ring", "p-ring", DeckZone.Mainboard, ["#ramp"], SolRing);
        deck.MarkAsClean();

        deck.ReplaceEntries([new DeckCardEntry("o-ring", "p-ring", 1, DeckZone.Mainboard, ["#ramp"], SolRing)]);

        Assert.False(deck.IsDirty);
    }

    [Fact]
    public void CatalogDataIsNotAChange()
    {
        var deck = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));
        deck.AddCard("o-ring", "p-ring", DeckZone.Mainboard, oracleCard: SolRing);
        deck.MarkAsClean();

        // e.g. a Scryfall re-import fixed the type line since the commit was made
        deck.ReplaceEntries([new DeckCardEntry("o-ring", "p-ring", 1, DeckZone.Mainboard, oracleCard: new OracleCard("Sol Ring", "Artifact — Equipment", ColorIdentity.Parse("")))]);

        Assert.False(deck.IsDirty);
    }

    [Fact]
    public void ReplacedEntriesAreValidatedAgainstTheDeck()
    {
        var deck = Deck.Create(new DeckCommander("Talrand, Sky Summoner", ColorIdentity.Parse("U")));

        deck.ReplaceEntries([new DeckCardEntry("o-bolt", "p-bolt", 1, DeckZone.Mainboard, oracleCard: Bolt)]);

        Assert.True(deck.Entries.Single().HasColorIdentityViolation);
    }

    [Fact]
    public void ReplacingOneCardLeavesTheOthersAlone()
    {
        var deck = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));
        deck.AddCard("o-ring", "p-ring", DeckZone.Mainboard, oracleCard: SolRing);
        deck.AddCard("o-island", "p-island", DeckZone.Mainboard, oracleCard: Island);
        deck.AddCard("o-island", "p-island-2", DeckZone.Sideboard, oracleCard: Island);
        deck.MarkAsClean();

        deck.ReplaceCard("o-island", [new DeckCardEntry("o-island", "p-island", 3, DeckZone.Mainboard, oracleCard: Island)]);

        Assert.Equal(["o-island|p-island|3", "o-ring|p-ring|1"],
            deck.Entries.Select(entry => $"{entry.OracleId}|{entry.SelectedPrintingScryfallId}|{entry.Quantity}").Order());
        Assert.True(deck.IsDirty);
    }

    [Fact]
    public async Task RestoringACommitPutsItIntoTheWorkingCopyAndKeepsTheHistory()
    {
        await _service.RestoreAsync(DeckId, _deck, _first.Id);

        Assert.Equal(["o-island"], _deck.Entries.Select(entry => entry.OracleId));
        Assert.Equal(3, _deck.Entries.Single().Quantity);
        Assert.Equal(["#land"], _deck.Entries.Single().Tags);
        Assert.Equal(2, (await _service.GetHistoryAsync(DeckId)).Count);
        Assert.Equal("Sol Ring", Assert.Single((await _service.DiffWithHeadAsync(DeckId, _deck)).RemovedCards).Card.Name);
        Assert.True(_deck.IsDirty);
    }

    [Fact]
    public async Task AHardResetMovesHeadBackAndDeletesTheNewerCommits()
    {
        _deck.DecrementCard("p-island");
        var third = await _service.CommitChangesAsync(DeckId, _deck, "Fewer lands");

        var head = await _service.HardResetAsync(DeckId, _deck, _first.Id);

        Assert.Equal(_first.Id, head.Id);
        Assert.Equal([_first.Id], (await _service.GetHistoryAsync(DeckId)).Select(commit => commit.Id));
        Assert.Null(await _store.GetAsync(DeckId, third.Id));
        Assert.Null(await _store.GetAsync(DeckId, _second.Id));
        Assert.True((await _service.DiffWithHeadAsync(DeckId, _deck)).IsEmpty);
        Assert.False(_deck.IsDirty);
    }

    [Fact]
    public async Task ACardAbsentFromTheCommitIsRemovedByASingleCardRestore()
    {
        await _service.RestoreCardAsync(DeckId, _deck, _first.Id, "o-ring");

        Assert.Equal(["o-island"], _deck.Entries.Select(entry => entry.OracleId));
    }

    [Fact]
    public async Task ASingleCardRestoreBringsBackQuantityZonePrintingAndTags()
    {
        _deck.DecrementCard("p-island");
        _deck.DecrementCard("p-island");
        _deck.MoveCard("p-island", DeckZone.Considering);
        _deck.ChangePrinting("p-island", "p-island-2");
        _deck.RemoveTag("p-island-2", "#land");
        _deck.RemoveCard("p-ring");

        await _service.RestoreCardAsync(DeckId, _deck, _second.Id, "o-island");

        var island = _deck.Entries.Single(entry => entry.OracleId == "o-island");
        Assert.Equal(("p-island", 3, DeckZone.Mainboard), (island.SelectedPrintingScryfallId, island.Quantity, island.Zone));
        Assert.Equal(["#land"], island.Tags);
        Assert.DoesNotContain(_deck.Entries, entry => entry.OracleId == "o-ring"); // the other cards keep their changes
    }

    [Fact]
    public void ACommitsOwnChangeIsUndoneFromItsParentOrBroughtBackFromTheCommit()
    {
        DeckCommit[] history = [_second, _first];

        Assert.Same(_first, _service.RestoreSourceOf(_second, history, _deck, "o-ring"));  // still as committed: undo

        _deck.IncrementCard("p-ring");
        Assert.Same(_second, _service.RestoreSourceOf(_second, history, _deck, "o-ring")); // changed since: as committed

        _deck.RemoveCard("p-ring");
        Assert.Same(_second, _service.RestoreSourceOf(_second, history, _deck, "o-ring")); // gone since: brought back
        Assert.Null(_service.RestoreSourceOf(_first, history, _deck, "o-island"));         // initial commit, unchanged
    }

    [Fact]
    public void APrintingSwitchedSinceTheCommitDoesNotHideTheUndoOfItsChange()
    {
        _deck.ChangePrinting("p-ring", "p-ring-lea");

        Assert.Same(_first, _service.RestoreSourceOf(_second, [_second, _first], _deck, "o-ring"));
    }

    [Fact]
    public async Task APrintingSwitchAloneCannotBeCommitted()
    {
        _deck.ChangePrinting("p-ring", "p-ring-lea");

        Assert.True(_service.DiffWith(_second, _deck).IsEmpty);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CommitChangesAsync(DeckId, _deck, "New art"));
    }

    [Fact]
    public async Task TheCommanderCardIsNeverUndoneOutOfTheDeck()
    {
        _deck.AddCard("o-talrand", "p-talrand", DeckZone.Commander, oracleCard: new OracleCard("Talrand, Sky Summoner", "Legendary Creature", ColorIdentity.Parse("U")));
        var third = await _service.CommitChangesAsync(DeckId, _deck, "Commander card");

        Assert.Null(_service.RestoreSourceOf(third, [third, _second, _first], _deck, "o-talrand"));
    }

    [Fact]
    public async Task AnUnknownCommitCannotBeRestored()
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.RestoreAsync(DeckId, _deck, "nope"));

        Assert.Equal("The commit is not in the history of this deck.", error.Message);
    }
}
