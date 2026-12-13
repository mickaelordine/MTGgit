using System.Collections;
using System.Windows;
using System.Windows.Media;

namespace CommanderDeckBuilder.UI;

/// \brief The color wheel of the Info section: one ring slice per color, in the mana colors.
public sealed class DonutChart : FrameworkElement
{
    /// \brief Identifies the Slices property.
    public static readonly DependencyProperty SlicesProperty = DependencyProperty.Register(
        nameof(Slices), typeof(IEnumerable), typeof(DonutChart), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// \brief Identifies the Thickness property.
    public static readonly DependencyProperty ThicknessProperty = DependencyProperty.Register(
        nameof(Thickness), typeof(double), typeof(DonutChart), new FrameworkPropertyMetadata(34.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// \brief Identifies the GapBrush property (the line between two slices: the background behind the chart).
    public static readonly DependencyProperty GapBrushProperty = DependencyProperty.Register(
        nameof(GapBrush), typeof(Brush), typeof(DonutChart), new FrameworkPropertyMetadata(Brushes.Transparent, FrameworkPropertyMetadataOptions.AffectsRender));

    /// \brief Gets or sets the slices (ColorSlice items).
    public IEnumerable? Slices
    {
        get => (IEnumerable?)GetValue(SlicesProperty);
        set => SetValue(SlicesProperty, value);
    }

    /// \brief Gets or sets the ring thickness.
    public double Thickness
    {
        get => (double)GetValue(ThicknessProperty);
        set => SetValue(ThicknessProperty, value);
    }

    /// \brief Gets or sets the brush of the line between two slices.
    public Brush GapBrush
    {
        get => (Brush)GetValue(GapBrushProperty);
        set => SetValue(GapBrushProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        var slices = Slices?.OfType<ColorSlice>().Where(slice => slice.Share > 0).ToArray() ?? [];
        var radius = (Math.Min(ActualWidth, ActualHeight) - Thickness) / 2;
        if (slices.Length == 0 || radius <= 0)
        {
            return;
        }

        var center = new Point(ActualWidth / 2, ActualHeight / 2);
        if (slices.Length == 1)
        {
            drawingContext.DrawEllipse(null, new Pen(BrushOf(slices[0].Color), Thickness), center, radius, radius);
            return;
        }

        var gap = new Pen(GapBrush, 2);
        var start = -90.0; // the first color starts at the top
        foreach (var slice in slices)
        {
            var sweep = slice.Share * 360;
            drawingContext.DrawGeometry(null, new Pen(BrushOf(slice.Color), Thickness) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat },
                Arc(center, radius, start, sweep));
            drawingContext.DrawLine(gap, PointAt(center, radius - Thickness / 2, start), PointAt(center, radius + Thickness / 2, start));
            start += sweep;
        }
    }

    private static SolidColorBrush BrushOf(char color)
    {
        var brush = new SolidColorBrush(ManaColorBrushConverter.ColorOf(color));
        brush.Freeze();
        return brush;
    }

    private static StreamGeometry Arc(Point center, double radius, double startDegrees, double sweepDegrees)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(PointAt(center, radius, startDegrees), false, false);
            context.ArcTo(PointAt(center, radius, startDegrees + sweepDegrees), new Size(radius, radius), 0, sweepDegrees > 180,
                SweepDirection.Clockwise, true, false);
        }

        geometry.Freeze();
        return geometry;
    }

    private static Point PointAt(Point center, double radius, double degrees)
    {
        var radians = degrees * Math.PI / 180;
        return new Point(center.X + radius * Math.Cos(radians), center.Y + radius * Math.Sin(radians));
    }
}
