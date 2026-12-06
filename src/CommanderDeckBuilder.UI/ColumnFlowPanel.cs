using System.Windows;
using System.Windows.Controls;

namespace CommanderDeckBuilder.UI;

/// \brief Where one group goes: its column and its top inside that column.
/// \param Column The zero-based column.
/// \param Top The distance from the top of the column.
public readonly record struct ColumnSlot(int Column, double Top);

/// \brief The column-flow rule: groups stack top to bottom; a group that does not fit the rest of the column starts the next one.
public static class ColumnFlow
{
    /// \brief Places groups in columns, never splitting a group.
    /// \param heights The group heights, in display order.
    /// \param columnHeight The column height; without a usable height every group stays in one column.
    /// \return One slot per group.
    public static IReadOnlyList<ColumnSlot> Place(IReadOnlyList<double> heights, double columnHeight)
    {
        ArgumentNullException.ThrowIfNull(heights);
        var bounded = double.IsFinite(columnHeight) && columnHeight > 0;
        var slots = new ColumnSlot[heights.Count];
        var column = 0;
        var top = 0d;
        for (var i = 0; i < heights.Count; i++)
        {
            if (bounded && top > 0 && top + heights[i] > columnHeight)
            {
                column++;
                top = 0;
            }

            slots[i] = new ColumnSlot(column, top);
            top += heights[i];
        }

        return slots;
    }
}

/// \brief Lays out deck groups in fixed-width columns that grow to the right (see ColumnFlow).
public sealed class ColumnFlowPanel : Panel
{
    /// \brief The width of every column.
    public static readonly DependencyProperty ColumnWidthProperty = DependencyProperty.Register(
        nameof(ColumnWidth), typeof(double), typeof(ColumnFlowPanel),
        new FrameworkPropertyMetadata(280d, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// \brief The height groups fill before starting a new column (usually the visible height).
    public static readonly DependencyProperty ColumnHeightProperty = DependencyProperty.Register(
        nameof(ColumnHeight), typeof(double), typeof(ColumnFlowPanel),
        new FrameworkPropertyMetadata(double.PositiveInfinity, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// \brief Gets or sets the width of every column.
    public double ColumnWidth
    {
        get => (double)GetValue(ColumnWidthProperty);
        set => SetValue(ColumnWidthProperty, value);
    }

    /// \brief Gets or sets the height groups fill before starting a new column.
    public double ColumnHeight
    {
        get => (double)GetValue(ColumnHeightProperty);
        set => SetValue(ColumnHeightProperty, value);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(new Size(ColumnWidth, double.PositiveInfinity));
        }

        var slots = Place();
        var columns = slots.Count == 0 ? 0 : slots.Max(slot => slot.Column) + 1;
        var height = slots.Select((slot, i) => slot.Top + InternalChildren[i].DesiredSize.Height).DefaultIfEmpty(0).Max();
        return new Size(columns * ColumnWidth, height);
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        var slots = Place();
        for (var i = 0; i < slots.Count; i++)
        {
            var child = InternalChildren[i];
            child.Arrange(new Rect(slots[i].Column * ColumnWidth, slots[i].Top, ColumnWidth, child.DesiredSize.Height));
        }

        return finalSize;
    }

    private IReadOnlyList<ColumnSlot> Place() =>
        ColumnFlow.Place(InternalChildren.Cast<UIElement>().Select(child => child.DesiredSize.Height).ToArray(), ColumnHeight);
}
