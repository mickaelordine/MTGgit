using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.UI;

/// \brief How the battlefield table is zoomed: a table point p is drawn at p × Scale + Offset (in table units, the whole
/// table being fitted to the space it has).
/// \param Scale The zoom, from 1 (the whole table) to MaxScale.
/// \param OffsetX The horizontal shift of the zoomed table (between Width × (1 − Scale) and 0, so no empty border shows).
/// \param OffsetY The vertical shift of the zoomed table (between Height × (1 − Scale) and 0).
public sealed record PlaytestZoom(double Scale, double OffsetX, double OffsetY)
{
    /// \brief The largest zoom.
    public const double MaxScale = 4;

    /// \brief How much one wheel notch (a delta of 120) zooms.
    private const double StepPerNotch = 1.2;

    /// \brief Gets the whole table, not zoomed.
    public static PlaytestZoom Fit { get; } = new(1, 0, 0);

    /// \brief Zooms in (positive delta) or out (negative delta) around a table point, which stays under the mouse.
    /// \param x The point under the mouse, from the left edge of the table (table units).
    /// \param y The point under the mouse, from the top edge of the table.
    /// \param wheelDelta The mouse wheel delta (120 per notch).
    /// \return The new zoom, kept between the whole table and MaxScale and inside the table.
    public PlaytestZoom ZoomAt(double x, double y, double wheelDelta)
    {
        var scale = Math.Clamp(Scale * Math.Pow(StepPerNotch, wheelDelta / 120), 1, MaxScale);
        return Inside(scale, x * Scale + OffsetX - x * scale, y * Scale + OffsetY - y * scale);
    }

    /// \brief Moves the zoomed view (a drag with the right button); the whole table does not move.
    /// \param dx How far the table moves right (table units; negative moves it left).
    /// \param dy How far the table moves down (negative moves it up).
    /// \return The moved zoom, kept inside the table.
    public PlaytestZoom PanBy(double dx, double dy) => Inside(Scale, OffsetX + dx, OffsetY + dy);

    /// \brief A zoom whose shift keeps the view inside the table (no empty border shows).
    private static PlaytestZoom Inside(double scale, double offsetX, double offsetY) =>
        new(scale,
            Math.Clamp(offsetX, PlaytestTable.Width * (1 - scale), 0),
            Math.Clamp(offsetY, PlaytestTable.Height * (1 - scale), 0));
}
