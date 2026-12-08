namespace CommanderDeckBuilder.Core;

/// \brief The stage of a playtest game.
public enum PlaytestPhase
{
    /// \brief Choosing the opening hand (draw 7, mulligan or keep).
    Mulligan,

    /// \brief The hand is kept: turns are being played.
    Playing,
}
