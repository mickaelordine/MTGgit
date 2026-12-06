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

    /// \brief Places groups, in display order, each into the currently shortest column (leftmost on a tie);
    ///        pinned groups (the lands) close the last column, and the others are balanced as if they were already there.
    /// \param heights The group heights, in display order.
    /// \param columns The number of columns (at least one).
    /// \param pinned Per group, whether it goes to the end of the last column; null pins none.
    /// \return One slot per group.
    public static IReadOnlyList<ColumnSlot> Place(IReadOnlyList<double> heights, int columns, IReadOnlyList<bool>? pinned = null)
    {
        ArgumentNullException.ThrowIfNull(heights);
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 1);
        bool IsPinned(int i) => pinned is not null && i < pinned.Count && pinned[i];

        var last = columns - 1;
        var bottoms = new double[columns];
        var loads = new double[columns];
        loads[last] = Enumerable.Range(0, heights.Count).Where(IsPinned).Sum(i => heights[i]);
        var slots = new ColumnSlot[heights.Count];
        for (var i = 0; i < heights.Count; i++)
        {
            if (IsPinned(i))
            {
                continue;
            }

            var column = Array.IndexOf(loads, loads.Min());
            slots[i] = new ColumnSlot(column, bottoms[column]);
            bottoms[column] += heights[i];
            loads[column] += heights[i];
        }

        for (var i = 0; i < heights.Count; i++)
        {
            if (IsPinned(i))
            {
                slots[i] = new ColumnSlot(last, bottoms[last]);
                bottoms[last] += heights[i];
            }
        }

        return slots;
    }
}

/// \brief Lays out deck groups in columns that share the available width (see ColumnFlow); it never asks for more width.
public sealed class ColumnFlowPanel : Panel
{
    /// \brief Marks a child that closes the view: it goes to the end of the last column (the lands).
    public static readonly DependencyProperty PinToEndProperty = DependencyProperty.RegisterAttached(
        "PinToEnd", typeof(bool), typeof(ColumnFlowPanel),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsParentMeasure | FrameworkPropertyMetadataOptions.AffectsParentArrange));

    /// \brief Gets whether the child is pinned to the end of the view.
    public static bool GetPinToEnd(UIElement element) => (bool)element.GetValue(PinToEndProperty);

    /// \brief Sets whether the child is pinned to the end of the view.
    public static void SetPinToEnd(UIElement element, bool value) => element.SetValue(PinToEndProperty, value);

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

    private IReadOnlyList<ColumnSlot> Place(int columns)
    {
        var children = InternalChildren.Cast<UIElement>().ToArray();
        return ColumnFlow.Place(children.Select(child => child.DesiredSize.Height).ToArray(), columns, children.Select(GetPinToEnd).ToArray());
    }
}
