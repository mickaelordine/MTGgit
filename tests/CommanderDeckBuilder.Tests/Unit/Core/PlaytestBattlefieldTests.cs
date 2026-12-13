using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Battlefield card state, tokens, turns and life (#21 steps 3, 5 and 6).
public sealed class PlaytestBattlefieldTests
{
    // Suite: battlefield card state and tokens
    [Fact]
    public void ACardCanBeTappedAndUntapped()
    {
        var (game, id) = WithPermanent();

        var tapped = game.Tap(id);

        Assert.True(Card(tapped, id).Tapped);
        Assert.False(Card(tapped.Untap(id), id).Tapped);
    }

    [Fact]
    public void ACardCanBeTurnedFaceDownAndBackUp()
    {
        var (game, id) = WithPermanent();

        var faceDown = game.ToggleFaceDown(id);

        Assert.True(Card(faceDown, id).FaceDown);
        Assert.False(Card(faceDown.ToggleFaceDown(id), id).FaceDown);
    }

    [Fact]
    public void ADoubleFacedCardCanBeTransformedAndBackWithALogLineAndAnUndoStep()
    {
        var (game, id) = WithPermanent();

        var transformed = game.Transform(id);

        Assert.True(Card(transformed, id).Transformed);
        Assert.EndsWith($"transformed {Card(game, id).Card.Name}", transformed.Log[^1]);
        Assert.False(Card(transformed.Transform(id), id).Transformed);
        Assert.False(Card(transformed.Undo(), id).Transformed);
    }

    [Fact]
    public void ATransformedCardIsBackOnItsFrontFaceWhenItLeavesTheBattlefield()
    {
        var (game, id) = WithPermanent();

        var inHand = game.Transform(id).MoveCard(id, PlaytestZone.Hand);

        Assert.False(Card(inHand, id).Transformed);
    }

    [Fact]
    public void CountersAddUpByType()
    {
        var (game, id) = WithPermanent();

        var countered = game.AddCounter(id, "+1/+1", 2).AddCounter(id, "+1/+1", 1).AddCounter(id, "loyalty", 3);

        Assert.Equal(3, Card(countered, id).Counters["+1/+1"]);
        Assert.Equal(3, Card(countered, id).Counters["loyalty"]);
    }

    [Fact]
    public void ACounterThatReachesZeroIsRemoved()
    {
        var (game, id) = WithPermanent();

        var countered = game.AddCounter(id, "+1/+1", 2).AddCounter(id, "+1/+1", -2);

        Assert.False(Card(countered, id).Counters.ContainsKey("+1/+1"));
    }

    [Fact]
    public void CreatedTokensAppearOnTheBattlefield()
    {
        var game = KeptGame();

        var withTokens = game.CreateToken("Goblin", "1/1", 3);

        var tokens = withTokens.Battlefield.Where(card => card.IsToken).ToArray();
        Assert.Equal(3, tokens.Length);
        Assert.All(tokens, token => Assert.Equal(("Goblin", "1/1"), (token.Card.Name, token.Card.PowerToughness)));
        Assert.Equal(63, AllCards(withTokens).Select(card => card.InstanceId).Distinct().Count());
    }

    [Fact]
    public void ACardLeavingTheBattlefieldIsUntappedAndLosesItsCounters()
    {
        var (game, id) = WithPermanent();
        var used = game.Tap(id).AddCounter(id, "+1/+1", 2);

        var bounced = used.MoveCard(id, PlaytestZone.Hand);

        Assert.False(Card(bounced, id).Tapped);
        Assert.Empty(Card(bounced, id).Counters);
    }

    [Fact]
    public void ATokenLeavingTheBattlefieldIsRemovedFromTheGame()
    {
        var game = KeptGame().CreateToken("Goblin", "1/1", 1);
        var token = game.Battlefield.Single(card => card.IsToken);

        var died = game.MoveCard(token.InstanceId, PlaytestZone.Graveyard);

        Assert.DoesNotContain(AllCards(died), card => card.InstanceId == token.InstanceId);
    }

    // verification
    [Fact]
    public void TheCountOfDeckCardsIgnoresTokens()
    {
        var game = KeptGame().CreateToken("Treasure", "", 2);
        var treasure = game.Battlefield.First(card => card.IsToken);
        var played = game.Hand[0];

        var moved = game.MoveCard(played.InstanceId, PlaytestZone.Battlefield).MoveCard(treasure.InstanceId, PlaytestZone.Exile);

        Assert.Equal(60, AllCards(moved).Count(card => !card.IsToken));
        Assert.Single(moved.Battlefield, card => card.IsToken);
        Assert.Null(treasure.Card.PowerToughness);
    }

    [Fact]
    public void ACardCanBeExiledFaceDown()
    {
        var game = KeptGame();
        var id = game.Hand[0].InstanceId;

        var exiled = game.MoveCard(id, PlaytestZone.Exile).ToggleFaceDown(id);

        Assert.True(exiled.Exile[0].FaceDown);
    }

    // Suite: turns and life
    [Fact]
    public void TheNextTurnUntapsEverythingAndDrawsACard()
    {
        var (game, id) = WithPermanent();
        var tapped = game.Tap(id);

        var next = tapped.NextTurn();

        Assert.Equal(2, next.Turn);
        Assert.DoesNotContain(next.Battlefield, card => card.Tapped);
        Assert.Equal(tapped.Hand.Count + 1, next.Hand.Count);
    }

    [Fact]
    public void UntapAllUntapsEveryPermanent()
    {
        var game = KeptGame();
        var played = game.MoveCard(game.Hand[0].InstanceId, PlaytestZone.Battlefield).MoveCard(game.Hand[1].InstanceId, PlaytestZone.Battlefield);
        var tapped = played.Tap(game.Hand[0].InstanceId).Tap(game.Hand[1].InstanceId);

        Assert.DoesNotContain(tapped.UntapAll().Battlefield, card => card.Tapped);
        Assert.Equal(tapped.Turn, tapped.UntapAll().Turn);
    }

    [Fact]
    public void LifeChangesByTheDelta()
    {
        var game = KeptGame();

        Assert.Equal(17, game.ChangeLife(-4).ChangeLife(1).Life);
    }

    [Fact]
    public void OnThePlayTheFirstTurnSkipsTheDrawAndOnTheDrawItDoesNot()
    {
        var game = PlaytestState.New(PlaytestCards.Distinct(60), [], seed: 41).StartGame();

        Assert.Equal(7, game.KeepHand([]).Hand.Count);
        Assert.Equal(8, game.KeepHand([], onThePlay: false).Hand.Count);
    }

    private static PlaytestState KeptGame() => PlaytestState.New(PlaytestCards.Distinct(60), [], seed: 41).StartGame().KeepHand([]);

    private static (PlaytestState Game, int Id) WithPermanent()
    {
        var game = KeptGame();
        var id = game.Hand[0].InstanceId;
        return (game.MoveCard(id, PlaytestZone.Battlefield), id);
    }

    private static PlaytestCard Card(PlaytestState game, int id) => AllCards(game).Single(card => card.InstanceId == id);

    [Fact]
    public void ATokenOfTheDeckKeepsItsTypeAndPicture()
    {
        var goblin = new PlaytestCardInfo("Goblin", string.Empty, "token-goblin", "Token Creature — Goblin", 0, "1/1");

        var game = KeptGame().CreateToken(goblin, 2);

        Assert.Equal(2, game.Battlefield.Count(card => card.IsToken && card.Card == goblin));
        Assert.EndsWith("created 2 Goblin token(s)", game.Log[^1]);
    }

    [Fact]
    public void RemovingACounterTheCardDoesNotHaveChangesNothing()
    {
        var game = KeptGame();
        var id = game.Hand[0].InstanceId;
        game = game.MoveCard(id, PlaytestZone.Battlefield);

        Assert.Same(game, game.AddCounter(id, "Loyalty", -1));
    }

    private static PlaytestCard[] AllCards(PlaytestState game) => Enum.GetValues<PlaytestZone>().SelectMany(game.Cards).ToArray();
}
