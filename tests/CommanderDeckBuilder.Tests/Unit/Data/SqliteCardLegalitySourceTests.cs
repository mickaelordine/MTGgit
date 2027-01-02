using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;

namespace CommanderDeckBuilder.Tests;

/// \brief Which cards the catalog says cannot be played in Commander.
public sealed class SqliteCardLegalitySourceTests
{
    [Fact]
    public async Task OnlyTheCardsThatCannotBePlayedAreReturned()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        fixture.InsertCard("lotus", "Black Lotus", "black lotus", "", false, commanderLegality: "banned");
        fixture.InsertCard("acorn", "Acorn Card", "acorn card", "", false, commanderLegality: "not_legal");
        fixture.InsertCard("ring", "Sol Ring", "sol ring", "", false, commanderLegality: "legal");
        fixture.InsertCard("old", "Unknown", "unknown", "", false);
        fixture.InsertCard("other", "Not asked", "not asked", "", false, commanderLegality: "banned");

        var bans = await new SqliteCardLegalitySource(fixture.Paths).GetBansAsync(["lotus", "acorn", "ring", "old", "missing"]);

        Assert.Equal([("acorn", CardBan.NotLegal), ("lotus", CardBan.Banned)], bans.Select(ban => (ban.Key, ban.Value)).Order());
    }
}
