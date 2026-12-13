using System.Collections.Immutable;

namespace CommanderDeckBuilder.Core;

/// \brief One physical copy in a playtest game (4 Islands are 4 instances), with its table state.
public sealed record PlaytestCard
{
    /// \brief Creates a copy.
    /// \param instanceId The id of this copy, unique within the game.
    /// \param card The card it is a copy of.
    public PlaytestCard(int instanceId, PlaytestCardInfo card)
    {
        ArgumentNullException.ThrowIfNull(card);
        InstanceId = instanceId;
        Card = card;
    }

    /// \brief Gets the id of this copy, unique within the game.
    public int InstanceId { get; }

    /// \brief Gets the card it is a copy of.
    public PlaytestCardInfo Card { get; }

    /// \brief Gets whether the card is tapped (turned 90°).
    public bool Tapped { get; internal init; }

    /// \brief Gets whether the card is a token (it leaves the game when it leaves the battlefield).
    public bool IsToken { get; internal init; }

    /// \brief Gets whether the card is face down (e.g. exiled face down).
    public bool FaceDown { get; internal init; }

    /// \brief Gets whether a double-faced card shows its back face (transformed); it is back on its front face once it
    ///        leaves the battlefield.
    public bool Transformed { get; internal init; }

    /// \brief Gets where the card is on the battlefield table (null in any other zone).
    public PlaytestPoint? Position { get; internal init; }

    /// \brief Gets the counters on the card by type (e.g. "+1/+1": 2, "loyalty": 3).
    public ImmutableSortedDictionary<string, int> Counters { get; internal init; } =
        ImmutableSortedDictionary<string, int>.Empty.WithComparers(StringComparer.OrdinalIgnoreCase);
}
