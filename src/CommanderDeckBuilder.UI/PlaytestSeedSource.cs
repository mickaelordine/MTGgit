namespace CommanderDeckBuilder.UI;

/// \brief Picks the seed of a new playtest game: the only place where a fresh random number is chosen
/// (every shuffle of the game then goes through the seeded generator of Core).
public interface IPlaytestSeedSource
{
    /// \brief Gets a new seed.
    /// \return The seed.
    int NextSeed();
}

/// \brief Seeds from the shared system random source.
public sealed class RandomPlaytestSeedSource : IPlaytestSeedSource
{
    /// <inheritdoc />
    public int NextSeed() => Random.Shared.Next();
}
