namespace CommanderDeckBuilder.Core;

/// \brief A zone of the playtest table.
public enum PlaytestZone
{
    /// \brief The library: ordered, index 0 = top; only its count is visible.
    Library,

    /// \brief The hand.
    Hand,

    /// \brief The battlefield: cards can be tapped and carry counters.
    Battlefield,

    /// \brief The graveyard: ordered, index 0 = top (the last card put there).
    Graveyard,

    /// \brief Exile: ordered, index 0 = top.
    Exile,

    /// \brief The command zone (Commander format).
    Command,
}
