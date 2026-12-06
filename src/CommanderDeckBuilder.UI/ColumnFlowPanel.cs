using System.Windows;
using System.Windows.Controls;

namespace CommanderDeckBuilder.UI;

/// \brief Where one group goes: its column and its top inside that column.
/// \param Column The zero-based column.
/// \param Top The distance from the top of the column.
public readonly record struct ColumnSlot(int Column, double Top);

/// \brief The column-flow rule: as many columns as fit the width; each group goes to the shortest column, so the
///        view only grows downwards (never sideways) and a group is never split.
public static class ColumnFlow
{
    /// \brief How many columns of at least the given width fit.
    /// \param width The available width; unknown or too small means one column.
    /// \param minColumnWidth The narrowest a column may be.
    /// \return At least one.
    public static int ColumnsFor(double width, double minColumnWidth) =>
        double.IsFinite(width) && minColumnWidth > 0 && width >= minColumnWidth
            ? (int)Math.Floor(width / minColumnWidth)
            : 1;

    /// \brief Places groups, in display order, each into the currently shortest column (leftmost on a tie).
    /// \param heights The group heights, in display order.
    /// \param columns The number of columns (at least one).
    /// \return One slot per group.
    public static IReadOnlyList<ColumnSlot> Place(IReadOnlyList<double> heights, int columns)
    {
        ArgumentNullException.ThrowIfNull(heights);
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        var bottoms = new double[columns];
        var slots = new ColumnSlot[heights.Count];
        for (var i = 0; i < heights.Count; i++)
        {
            var column = Array.IndexOf(bottoms, bottoms.Min());
            slots[i] = new ColumnSlot(column, bottoms[column]);
            bottoms[column] += heights[i];
        }

        return slots;
    }
}

/// \brief Lays out deck groups in columns that share the available width (see ColumnFlow); it never asks for more width.
public sealed class ColumnFlowPanel : Panel
{
    /// \brief The narrowest a column may be.
    public static readonly DependencyProperty MinColumnWidthProperty = DependencyProperty.Register(
        nameof(MinColumnWidth), typeof(double), typeof(ColumnFlowPanel),
        new FrameworkPropertyMetadata(280d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// \brief Gets or sets the narrowest a column may be.
    public double MinColumnWidth
    {
        get => (double)GetValue(MinColumnWidthProperty);
        set => SetValue(MinColumnWidthProperty, value);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        var columns = ColumnFlow.ColumnsFor(availableSize.Width, MinColumnWidth);
        var columnWidth = ColumnWidth(availableSize.Width, columns);
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new Size(columnWidth, double.PositiveInfinity));
        }

        var slots = Place(columns);
        var height = slots.Select((slot, i) => slot.Top + InternalChildren[i].DesiredSize.Height).DefaultIfEmpty(0).Max();
        return new Size(columns * columnWidth, height);
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        var columns = ColumnFlow.ColumnsFor(finalSize.Width, MinColumnWidth);
        var columnWidth = ColumnWidth(finalSize.Width, columns);
        var slots = Place(columns);
        for (var i = 0; i < slots.Count; i++)
        {
            var child = InternalChildren[i];
            child.Arrange(new Rect(slots[i].Column * columnWidth, slots[i].Top, columnWidth, child.DesiredSize.Height));
        }

        return finalSize;
    }

    /// \brief The columns share the width; with no known width a column is MinColumnWidth wide.
    private double ColumnWidth(double width, int columns) =>
        double.IsFinite(width) && width >= MinColumnWidth ? width / columns : MinColumnWidth;

    private IReadOnlyList<ColumnSlot> Place(int columns) =>
        ColumnFlow.Place(InternalChildren.Cast<UIElement>().Select(child => child.DesiredSize.Height).ToArray(), columns);
}
