namespace CommanderDeckBuilder.Core;

/// \brief A point of the playtest table, in table units (see PlaytestTable): the top-left corner of a card.
/// \param X Distance from the left edge.
/// \param Y Distance from the top edge.
public readonly record struct PlaytestPoint(double X, double Y);
