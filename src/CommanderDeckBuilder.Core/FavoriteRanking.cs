namespace CommanderDeckBuilder.Core;

/// \brief The favorite decks, ranked 1 to 5 (immutable: every change returns a new ranking).
public sealed class FavoriteRanking
{
    /// \brief The most favorite decks.
    public const int Capacity = 5;

    private readonly Guid[] _decks;

    /// \brief Creates a ranking.
    /// \param decks The favorite decks, best first (duplicates are ignored).
    public FavoriteRanking(IEnumerable<Guid> decks)
    {
        ArgumentNullException.ThrowIfNull(decks);
        _decks = decks.Distinct().ToArray();
        if (_decks.Length > Capacity)
        {
            throw new ArgumentException($"At most {Capacity} favorite decks.", nameof(decks));
        }
    }

    /// \brief Gets the ranking without favorites.
    public static FavoriteRanking Empty { get; } = new([]);

    /// \brief Gets the favorite decks, rank 1 first.
    public IReadOnlyList<Guid> Decks => _decks;

    /// \brief Gets whether no other deck can be starred.
    public bool IsFull => _decks.Length == Capacity;

    /// \brief Rebuilds the ranking from stored ranks.
    /// \param ranks Each deck with its rank, or null when it is not a favorite.
    /// \return The ranking, ordered by rank.
    public static FavoriteRanking FromRanks(IEnumerable<(Guid Deck, int? Rank)> ranks)
    {
        ArgumentNullException.ThrowIfNull(ranks);
        return new FavoriteRanking(ranks.Where(rank => rank.Rank is not null).OrderBy(rank => rank.Rank).Select(rank => rank.Deck));
    }

    /// \brief Gets the rank of a deck.
    /// \param deck The deck.
    /// \return 1 to 5, or null when the deck is not a favorite.
    public int? RankOf(Guid deck)
    {
        var index = Array.IndexOf(_decks, deck);
        return index < 0 ? null : index + 1;
    }

    /// \brief Orders decks as the library shows them: favorites by rank, then the other decks by name.
    /// \param decks The decks.
    /// \param idOf Gets a deck's identifier.
    /// \param nameOf Gets a deck's name.
    /// \return The ordered decks.
    public IReadOnlyList<T> Order<T>(IEnumerable<T> decks, Func<T, Guid> idOf, Func<T, string> nameOf)
    {
        ArgumentNullException.ThrowIfNull(decks);
        ArgumentNullException.ThrowIfNull(idOf);
        ArgumentNullException.ThrowIfNull(nameOf);
        return decks
            .OrderBy(deck => RankOf(idOf(deck)) ?? int.MaxValue)
            .ThenBy(nameOf, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
    }

    /// \brief Stars a deck: it takes the last rank.
    /// \param deck The deck.
    /// \return The new ranking (this one when the deck is already a favorite).
    /// \exception InvalidOperationException Thrown when there are already 5 favorites.
    public FavoriteRanking Star(Guid deck)
    {
        if (RankOf(deck) is not null)
        {
            return this;
        }

        return IsFull
            ? throw new InvalidOperationException($"Only {Capacity} decks can be favorites: remove a star first.")
            : new FavoriteRanking([.. _decks, deck]);
    }

    /// \brief Removes a deck from the favorites; the ranks below move up.
    /// \param deck The deck.
    /// \return The new ranking (this one when the deck is not a favorite).
    public FavoriteRanking Unstar(Guid deck) =>
        RankOf(deck) is null ? this : new FavoriteRanking(_decks.Where(favorite => favorite != deck));

    /// \brief Swaps a favorite with the one ranked just above it.
    /// \param deck The deck.
    /// \return The new ranking.
    public FavoriteRanking MoveUp(Guid deck) => Swap(deck, -1);

    /// \brief Swaps a favorite with the one ranked just below it.
    /// \param deck The deck.
    /// \return The new ranking.
    public FavoriteRanking MoveDown(Guid deck) => Swap(deck, +1);

    private FavoriteRanking Swap(Guid deck, int offset)
    {
        var index = Array.IndexOf(_decks, deck);
        var other = index + offset;
        if (index < 0 || other < 0 || other >= _decks.Length)
        {
            return this;
        }

        var decks = _decks.ToArray();
        (decks[index], decks[other]) = (decks[other], decks[index]);
        return new FavoriteRanking(decks);
    }
}
