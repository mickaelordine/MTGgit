namespace CommanderDeckBuilder.Core;

/// \brief The size of the playtest table and of its cards, in table units (the app draws one unit as one pixel).
/// \details The table is cut into square slots, where cards without a chosen point are placed.
public static class PlaytestTable
{
    /// \brief The width of the table.
    public const double Width = 1680;

    /// \brief The height of the table.
    public const double Height = 840;

    /// \brief The width of an untapped card.
    public const double CardWidth = 92;

    /// \brief The height of an untapped card.
    public const double CardHeight = 128;

    /// \brief The side of a slot (wide enough for a tapped card).
    public const double SlotSize = 140;

    /// \brief Gets how many slots a row of the table has.
    public static int Columns => (int)(Width / SlotSize);

    /// \brief Gets how many rows of slots the table has.
    public static int Rows => (int)(Height / SlotSize);

    /// \brief Gets the top-left corner of a slot, row by row; past the last slot the numbering starts again from the first.
    /// \param index The slot number, from 0.
    /// \return Its corner.
    public static PlaytestPoint Slot(int index)
    {
        var slot = index % (Columns * Rows);
        return new(slot % Columns * SlotSize, slot / Columns * SlotSize);
    }

    /// \brief Gets a point moved inside the table, so that a card placed there is wholly on it.
    /// \param point The point asked for.
    /// \param tapped Whether the card is tapped (turned: wider than tall).
    /// \return The nearest point where the card fits.
    public static PlaytestPoint Inside(PlaytestPoint point, bool tapped)
    {
        var (width, height) = Footprint(tapped);
        return new(Math.Clamp(point.X, 0, Width - width), Math.Clamp(point.Y, 0, Height - height));
    }

    /// \brief Gets whether a card covers part of a slot (a tapped card is turned: wider than tall).
    /// \param card The top-left corner of the card.
    /// \param tapped Whether the card is tapped.
    /// \param slot The top-left corner of the slot.
    /// \return True when they overlap.
    public static bool Covers(PlaytestPoint card, bool tapped, PlaytestPoint slot)
    {
        var (width, height) = Footprint(tapped);
        return card.X < slot.X + SlotSize && slot.X < card.X + width
            && card.Y < slot.Y + SlotSize && slot.Y < card.Y + height;
    }

    /// \brief Gets whether a selection rectangle touches a card (the corners may be given in any order).
    /// \param card The top-left corner of the card.
    /// \param tapped Whether the card is tapped.
    /// \param from One corner of the rectangle.
    /// \param to The opposite corner.
    /// \return True when they overlap.
    public static bool Touches(PlaytestPoint card, bool tapped, PlaytestPoint from, PlaytestPoint to)
    {
        var (width, height) = Footprint(tapped);
        return card.X < Math.Max(from.X, to.X) && Math.Min(from.X, to.X) < card.X + width
            && card.Y < Math.Max(from.Y, to.Y) && Math.Min(from.Y, to.Y) < card.Y + height;
    }

    /// \brief Gets the width and height a card takes on the table.
    private static (double Width, double Height) Footprint(bool tapped) => tapped ? (CardHeight, CardWidth) : (CardWidth, CardHeight);
}
