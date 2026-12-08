using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Builds the card data of playtest tests.
internal static class PlaytestCards
{
    /// \brief Gets one card's data.
    public static PlaytestCardInfo Card(string name, string typeLine = "Instant") =>
        new(name, name.ToLowerInvariant(), name.ToLowerInvariant() + "-print", typeLine, 1);

    /// \brief Gets `count` different cards named "Card 1".."Card N".
    public static PlaytestCardInfo[] Distinct(int count) =>
        Enumerable.Range(1, count).Select(number => Card($"Card {number}")).ToArray();
}
