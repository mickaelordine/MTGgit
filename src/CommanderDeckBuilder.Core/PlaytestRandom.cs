using System.Collections.Immutable;

namespace CommanderDeckBuilder.Core;

/// \brief The seeded random source of a playtest game (SplitMix64): every shuffle and random pick goes through it.
/// \details Immutable: each draw returns the next generator, so a game state can keep it and replay exactly.
public readonly record struct PlaytestRandom
{
    private readonly ulong _state;

    /// \brief Creates the generator of a seed.
    /// \param seed The game's seed; the same seed always gives the same sequence.
    public PlaytestRandom(int seed) => _state = unchecked((ulong)seed);

    private PlaytestRandom(ulong state) => _state = state;

    /// \brief Draws a number from 0 to max − 1.
    /// \param max The exclusive upper bound (at least 1).
    /// \return The number and the generator to use next.
    public (int Value, PlaytestRandom Next) NextBelow(int max)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(max, 1);
        var state = unchecked(_state + 0x9E3779B97F4A7C15UL);
        var mixed = state;
        mixed = unchecked((mixed ^ (mixed >> 30)) * 0xBF58476D1CE4E5B9UL);
        mixed = unchecked((mixed ^ (mixed >> 27)) * 0x94D049BB133111EBUL);
        mixed ^= mixed >> 31;
        return ((int)(mixed % (ulong)max), new PlaytestRandom(state));
    }

    /// \brief Shuffles items with Fisher-Yates.
    /// \param items The items to shuffle.
    /// \return The shuffled items and the generator to use next.
    public (ImmutableList<T> Items, PlaytestRandom Next) Shuffle<T>(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var shuffled = items.ToArray();
        var random = this;
        for (var last = shuffled.Length - 1; last > 0; last--)
        {
            (var swap, random) = random.NextBelow(last + 1);
            (shuffled[last], shuffled[swap]) = (shuffled[swap], shuffled[last]);
        }

        return (shuffled.ToImmutableList(), random);
    }
}
