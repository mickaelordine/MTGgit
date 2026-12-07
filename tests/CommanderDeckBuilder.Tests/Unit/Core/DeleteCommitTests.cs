using CommanderDeckBuilder.Core;
using Microsoft.Extensions.Time.Testing;

namespace CommanderDeckBuilder.Tests;

/// \brief Deleting a commit that is not worth keeping (round 6, R9).
public sealed class DeleteCommitTests
{
    private static readonly OracleCard SolRing = new("Sol Ring", "Artifact", ColorIdentity.Parse(""));
    private static readonly OracleCard Bolt = new("Lightning Bolt", "Instant", ColorIdentity.Parse("R"));
    private static readonly Guid DeckId = Guid.Parse("d0000000-0000-0000-0000-000000000001");

    private readonly InMemoryDeckHistoryStore _store = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 6, 15, 30, 0, TimeSpan.Zero));

    [Fact]
    public async Task DeletingAMiddleCommitLinksItsChildToItsParent()
    {
        var (service, deck, initial, ramp, bolt) = await ThreeCommitsAsync();

        var head = await service.DeleteCommitAsync(DeckId, ramp.Id);

        Assert.Equal(bolt.Id, head.Id);
        Assert.Equal([(bolt.Id, (string?)initial.Id), (initial.Id, null)],
            (await service.GetHistoryAsync(DeckId)).Select(commit => (commit.Id, commit.ParentId)));
        Assert.True((await service.DiffWithHeadAsync(DeckId, deck)).IsEmpty);
        Assert.Equal(2, service.DiffWithParent(head, await service.GetHistoryAsync(DeckId)).AddedCards.Count);
    }

    [Fact]
    public async Task DeletingHeadMovesHeadToItsParentAndKeepsTheWorkingCopy()
    {
        var (service, deck, _, ramp, bolt) = await ThreeCommitsAsync();

        var head = await service.DeleteCommitAsync(DeckId, bolt.Id);

        Assert.Equal(ramp.Id, head.Id);
        Assert.Equal(ramp.Id, (await _store.GetHeadAsync(DeckId))!.Id);
        Assert.Contains(deck.Entries, entry => entry.CardName == "Lightning Bolt");
        Assert.Single((await service.DiffWithHeadAsync(DeckId, deck)).AddedCards);
    }

    [Fact]
    public async Task TheInitialCommitCannotBeDeleted()
    {
        var (service, _, initial, _, _) = await ThreeCommitsAsync();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteCommitAsync(DeckId, initial.Id));

        Assert.Equal("The initial commit cannot be deleted.", error.Message);
        Assert.Equal(3, (await service.GetHistoryAsync(DeckId)).Count);
    }

    [Fact]
    public async Task ACommitOutsideTheHistoryCannotBeDeleted()
    {
        var (service, _, _, _, _) = await ThreeCommitsAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteCommitAsync(DeckId, "zzzzzzzz"));
        Assert.Equal(3, (await service.GetHistoryAsync(DeckId)).Count);
    }

    private async Task<(DeckVersionControlService Service, Deck Deck, DeckCommit Initial, DeckCommit Ramp, DeckCommit Bolt)> ThreeCommitsAsync()
    {
        var service = new DeckVersionControlService(_store, new DeckDiffService(), _time);
        var deck = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));
        deck.AddCard("o-krenko", "p-krenko", DeckZone.Commander, oracleCard: new OracleCard("Krenko, Mob Boss", "Legendary Creature", ColorIdentity.Parse("R")));
        var initial = await service.InitializeAsync(DeckId, deck);
        deck.AddCard("o-ring", "p-ring", DeckZone.Mainboard, oracleCard: SolRing);
        var ramp = await service.CommitChangesAsync(DeckId, deck, "Add ramp");
        deck.AddCard("o-bolt", "p-bolt", DeckZone.Mainboard, oracleCard: Bolt);
        var bolt = await service.CommitChangesAsync(DeckId, deck, "Add bolt");
        return (service, deck, initial, ramp, bolt);
    }
}
