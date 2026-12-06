using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

public sealed class FavoriteRankingTests
{
    private static readonly Guid Atraxa = Guid.Parse("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Krenko = Guid.Parse("00000000-0000-0000-0000-000000000002");
    private static readonly Guid Tymna = Guid.Parse("00000000-0000-0000-0000-000000000003");

    [Fact]
    public void AStarredDeckTakesTheNextRank()
    {
        var ranking = FavoriteRanking.Empty.Star(Atraxa).Star(Krenko);

        Assert.Equal(1, ranking.RankOf(Atraxa));
        Assert.Equal(2, ranking.RankOf(Krenko));
        Assert.Null(ranking.RankOf(Tymna));
    }

    [Fact]
    public void StarringAFavoriteAgainChangesNothing()
    {
        var ranking = FavoriteRanking.Empty.Star(Atraxa).Star(Krenko);

        Assert.Same(ranking, ranking.Star(Atraxa));
    }

    [Fact]
    public void ASixthFavoriteIsRefused()
    {
        var ranking = new FavoriteRanking(Enumerable.Range(1, FavoriteRanking.Capacity).Select(_ => Guid.NewGuid()));

        Assert.True(ranking.IsFull);
        var error = Assert.Throws<InvalidOperationException>(() => ranking.Star(Atraxa));
        Assert.Equal("Only 5 decks can be favorites: remove a star first.", error.Message);
    }

    [Fact]
    public void UnstarringCompactsTheRanks()
    {
        var ranking = FavoriteRanking.Empty.Star(Atraxa).Star(Krenko).Star(Tymna).Unstar(Atraxa);

        Assert.Equal([Krenko, Tymna], ranking.Decks);
        Assert.Same(ranking, ranking.Unstar(Atraxa));
    }

    [Fact]
    public void MovingUpSwapsWithTheDeckAboveAndTheTopStaysTop()
    {
        var ranking = FavoriteRanking.Empty.Star(Atraxa).Star(Krenko);

        Assert.Equal([Krenko, Atraxa], ranking.MoveUp(Krenko).Decks);
        Assert.Equal([Atraxa, Krenko], ranking.MoveUp(Atraxa).Decks);
    }

    [Fact]
    public void MovingDownSwapsWithTheDeckBelowAndTheBottomStaysBottom()
    {
        var ranking = FavoriteRanking.Empty.Star(Atraxa).Star(Krenko);

        Assert.Equal([Krenko, Atraxa], ranking.MoveDown(Atraxa).Decks);
        Assert.Equal([Atraxa, Krenko], ranking.MoveDown(Krenko).Decks);
    }

    [Fact]
    public void DecksAreOrderedFavoritesByRankThenTheOthersByName()
    {
        var ranking = FavoriteRanking.Empty.Star(Tymna).Star(Krenko);
        (Guid Id, string Name)[] decks = [(Atraxa, "zeta"), (Krenko, "Krenko"), (Guid.NewGuid(), "Alpha"), (Tymna, "Tymna")];

        var ordered = ranking.Order(decks, deck => deck.Id, deck => deck.Name);

        Assert.Equal(["Tymna", "Krenko", "Alpha", "zeta"], ordered.Select(deck => deck.Name));
    }

    [Fact]
    public void ARankingIsRebuiltFromStoredRanks()
    {
        var ranking = FavoriteRanking.FromRanks([(Krenko, 2), (Tymna, null), (Atraxa, 1)]);

        Assert.Equal([Atraxa, Krenko], ranking.Decks);
    }
}
