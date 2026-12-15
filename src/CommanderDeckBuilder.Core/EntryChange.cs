namespace CommanderDeckBuilder.Core;

/// \brief How a card changed in its zone since a snapshot, seen from the deck.
public enum EntryChange
{
    /// \brief It came in: new to the deck, into the Mainboard, more copies, or another printing.
    Added,

    /// \brief It went out: from the Mainboard to the Sideboard or Considering, or fewer copies.
    Removed,

    /// \brief It moved between the Sideboard and Considering: the Mainboard did not change.
    Moved,
}
