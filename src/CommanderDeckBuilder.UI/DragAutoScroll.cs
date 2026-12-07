namespace CommanderDeckBuilder.UI;

/// \brief How far the card area scrolls while a card is dragged over it: up in its upper quarter, down in its
///        lower quarter, faster nearer the edge; the middle stays still.
public static class DragAutoScroll
{
    /// \brief The largest scroll step (pixels per drag-over event), reached at the edge.
    public const double MaxStep = 24;

    /// \brief The share of the height, at the top and at the bottom, that scrolls.
    private const double BandShare = 0.25;

    /// \brief Gets the vertical scroll step for the mouse position.
    /// \param y The mouse position from the top of the card area.
    /// \param height The height of the card area.
    /// \return A negative step (up), a positive step (down) or 0.
    public static double StepFor(double y, double height)
    {
        if (height <= 0)
        {
            return 0;
        }

        var band = height * BandShare;
        if (y < band)
        {
            return -MaxStep * Depth(band - y, band);
        }

        if (y > height - band)
        {
            return MaxStep * Depth(y - (height - band), band);
        }

        return 0;
    }

    /// \brief How deep into a band the mouse is, from 0 (band border) to 1 (edge or beyond).
    private static double Depth(double distance, double band) => Math.Min(1, distance / band);
}
