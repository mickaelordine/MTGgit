using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The header tells whether the deck can be played, and why not.
public sealed class DeckLegalityHeaderTests
{
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");

    [Fact]
    public void ALegalDeckSaysSo() => Assert.Equal("✓ Legal", DeckLegalityText.Line(new DeckLegality(100, [], [], [], [])));

    [Fact]
    public void EveryProblemIsCountedAndNamed()
    {
        var legality = new DeckLegality(98, ["Black Lotus"], ["Acorn"], ["Giant Growth", "Llanowar Elves"], ["Sol Ring"]);

        Assert.Equal("98/100 · 1 banned · 1 not legal · 2 off-color · 1 over the copy limit", DeckLegalityText.Line(legality));
        var details = DeckLegalityText.Details(legality);
        Assert.Contains("Banned in Commander: Black Lotus", details);
        Assert.Contains("Outside the Commander's colors: Giant Growth, Llanowar Elves", details);
    }

    [Fact]
    public async Task TheLineFollowsTheDeck()
    {
        var harness = new UiHarness();
        var main = await UiHarness.WithCommanderAsync(harness, Cards.Card("Krenko, Mob Boss", "R"));
        harness.Legality.Bans[SolRing.OracleId] = CardBan.Banned;
        DeckZonesViewModelTests.Add(harness, SolRing);
        await main.LegalityUpdate;

        Assert.Contains("1 banned", main.LegalityText);
        Assert.Contains("Sol Ring", main.LegalityDetails);
        Assert.False(main.IsDeckLegal);

        harness.Session.Close();
        await main.LegalityUpdate;
        Assert.Null(main.LegalityText);
    }

    [Fact]
    public async Task NothingIsClaimedWhenTheCatalogCannotBeRead()
    {
        var harness = new UiHarness();
        harness.Legality.Fails = true;
        var main = await UiHarness.WithCommanderAsync(harness, Cards.Card("Krenko, Mob Boss", "R"));
        await main.LegalityUpdate;

        Assert.Null(main.LegalityText);
        Assert.False(main.IsDeckLegal);
    }
}
