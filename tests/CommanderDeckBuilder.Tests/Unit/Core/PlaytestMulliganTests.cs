using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Opening hand and London mulligan (#21 step 2).
public sealed class PlaytestMulliganTests
{
    // Suite: opening hand and London mulligan
    [Fact]
    public void StartingTheGameDrawsTheTopSevenCards()
    {
        var game = NewGame();

        var started = game.StartGame();

        Assert.Equal(game.Library.Take(7), started.Hand);
        Assert.Equal(game.Library.Skip(7), started.Library);
    }

    [Fact]
    public void AMulliganShufflesTheHandBackAndDrawsSevenAgain()
    {
        var started = NewGame().StartGame();

        var mulliganed = started.Mulligan();

        Assert.Equal(1, mulliganed.Mulligans);
        Assert.Equal(7, mulliganed.Hand.Count);
        Assert.Equal(53, mulliganed.Library.Count);
        Assert.NotEqual(Ids(started.Hand), Ids(mulliganed.Hand));
    }

    [Fact]
    public void KeepingAfterTwoMulligansPutsTheTwoChosenCardsAtTheBottom()
    {
        var game = NewGame().StartGame().Mulligan().Mulligan();
        var toBottom = new[] { game.Hand[4].InstanceId, game.Hand[1].InstanceId };

        var kept = game.KeepHand(toBottom);

        Assert.Equal(5, kept.Hand.Count);
        Assert.Equal(toBottom, Ids(kept.Library.TakeLast(2)));
        Assert.DoesNotContain(kept.Hand, card => toBottom.Contains(card.InstanceId));
        Assert.Equal((PlaytestPhase.Playing, 1), (kept.Phase, kept.Turn));
    }

    [Fact]
    public void KeepingWithTheWrongNumberOfCardsIsAnError()
    {
        var game = NewGame().StartGame().Mulligan().Mulligan();

        Assert.Throws<ArgumentException>(() => game.KeepHand([game.Hand[0].InstanceId]));
        Assert.Throws<ArgumentException>(() => game.KeepHand([]));
    }

    [Fact]
    public void KeepingWithACardThatIsNotInTheHandIsAnError()
    {
        var game = NewGame().StartGame().Mulligan();

        Assert.Throws<ArgumentException>(() => game.KeepHand([game.Library[0].InstanceId]));
    }

    [Fact]
    public void KeepingWithTheSameCardTwiceIsAnError()
    {
        var game = NewGame().StartGame().Mulligan().Mulligan();

        Assert.Throws<ArgumentException>(() => game.KeepHand([game.Hand[0].InstanceId, game.Hand[0].InstanceId]));
    }

    // verification
    [Fact]
    public void KeepingWithoutAMulliganKeepsTheSevenCards()
    {
        var game = NewGame().StartGame();

        var kept = game.KeepHand([]);

        Assert.Equal(game.Hand, kept.Hand);
        Assert.Equal((PlaytestPhase.Playing, 1), (kept.Phase, kept.Turn));
    }

    [Fact]
    public void TheTotalCardCountNeverChanges()
    {
        var game = NewGame().StartGame().Mulligan().Mulligan().Mulligan();
        var kept = game.KeepHand(game.Hand.Take(3).Select(card => card.InstanceId));

        Assert.Equal(60, kept.Hand.Count + kept.Library.Count);
        Assert.Equal(60, kept.Hand.Concat(kept.Library).Select(card => card.InstanceId).Distinct().Count());
    }

    [Fact]
    public void TheSameSeedGivesTheSameHandsAfterMulligans()
    {
        Assert.Equal(Ids(NewGame().StartGame().Mulligan().Hand), Ids(NewGame().StartGame().Mulligan().Hand));
    }

    private static PlaytestState NewGame() => PlaytestState.New(PlaytestCards.Distinct(60), [], seed: 11);

    private static int[] Ids(IEnumerable<PlaytestCard> cards) => cards.Select(card => card.InstanceId).ToArray();
}
