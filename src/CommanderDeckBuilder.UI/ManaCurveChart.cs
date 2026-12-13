using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace CommanderDeckBuilder.UI;

/// \brief The mana curve of the Info section: one line per color over the mana values 0…7 and 8+, with the tipping
/// point marked by a dashed line.
public sealed class ManaCurveChart : FrameworkElement
{
    /// \brief Identifies the Series property.
    public static readonly DependencyProperty SeriesProperty = DependencyProperty.Register(
        nameof(Series), typeof(IEnumerable), typeof(ManaCurveChart), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// \brief Identifies the Labels property.
    public static readonly DependencyProperty LabelsProperty = DependencyProperty.Register(
        nameof(Labels), typeof(IEnumerable), typeof(ManaCurveChart), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// \brief Identifies the Marker property (the tipping point).
    public static readonly DependencyProperty MarkerProperty = DependencyProperty.Register(
        nameof(Marker), typeof(int), typeof(ManaCurveChart), new FrameworkPropertyMetadata(-1, FrameworkPropertyMetadataOptions.AffectsRender));

    /// \brief Identifies the Foreground property (labels and marker).
    public static readonly DependencyProperty ForegroundProperty = DependencyProperty.Register(
        nameof(Foreground), typeof(Brush), typeof(ManaCurveChart), new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    /// \brief Identifies the GridBrush property.
    public static readonly DependencyProperty GridBrushProperty = DependencyProperty.Register(
        nameof(GridBrush), typeof(Brush), typeof(ManaCurveChart), new FrameworkPropertyMetadata(Brushes.LightGray, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double LeftAxis = 28;
    private const double BottomAxis = 22;
    private const double TopSpace = 18;

    /// \brief Gets or sets the lines (ManaCurveSeries items).
    public IEnumerable? Series
    {
        get => (IEnumerable?)GetValue(SeriesProperty);
        set => SetValue(SeriesProperty, value);
    }

    /// \brief Gets or sets the labels of the mana values ("0" … "8+").
    public IEnumerable? Labels
    {
        get => (IEnumerable?)GetValue(LabelsProperty);
        set => SetValue(LabelsProperty, value);
    }

    /// \brief Gets or sets the mana value marked as the tipping point (none when negative).
    public int Marker
    {
        get => (int)GetValue(MarkerProperty);
        set => SetValue(MarkerProperty, value);
    }

    /// \brief Gets or sets the brush of the labels and of the marker.
    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// \brief Gets or sets the brush of the grid lines.
    public Brush GridBrush
    {
        get => (Brush)GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        var labels = Labels?.Cast<object>().Select(label => label.ToString() ?? string.Empty).ToArray() ?? [];
        var series = Series?.OfType<ManaCurveSeries>().ToArray() ?? [];
        var width = ActualWidth - LeftAxis;
        var height = ActualHeight - BottomAxis - TopSpace;
        if (labels.Length < 2 || width <= 0 || height <= 0)
        {
            return;
        }

        var top = Math.Max(1, series.SelectMany(line => line.Counts).DefaultIfEmpty(0).Max());
        var step = width / (labels.Length - 1);
        Point At(int index, int count) => new(LeftAxis + index * step, TopSpace + height - count * height / top);

        var gridPen = new Pen(GridBrush, 1);
        foreach (var value in new[] { 0, (top + 1) / 2, top }.Distinct())
        {
            var y = At(0, value).Y;
            drawingContext.DrawLine(gridPen, new Point(LeftAxis, y), new Point(ActualWidth, y));
            DrawText(drawingContext, value.ToString(CultureInfo.InvariantCulture), new Point(LeftAxis - 6, y), TextAlignment.Right, centerVertically: true);
        }

        for (var index = 0; index < labels.Length; index++)
        {
            DrawText(drawingContext, labels[index], new Point(At(index, 0).X, TopSpace + height + 4), TextAlignment.Center, centerVertically: false);
        }

        if (Marker >= 0 && Marker < labels.Length)
        {
            var x = At(Marker, 0).X;
            var markerPen = new Pen(Foreground, 1.5) { DashStyle = DashStyles.Dash };
            drawingContext.DrawLine(markerPen, new Point(x, TopSpace), new Point(x, TopSpace + height));
            DrawText(drawingContext, "Tipping point", new Point(x, 0), TextAlignment.Center, centerVertically: false);
        }

        foreach (var line in series)
        {
            var brush = new SolidColorBrush(ManaColorBrushConverter.ColorOf(line.Color));
            brush.Freeze();
            var pen = new Pen(brush, 2.5) { LineJoin = PenLineJoin.Round };
            var points = line.Counts.Take(labels.Length).Select((count, index) => At(index, count)).ToArray();
            for (var index = 1; index < points.Length; index++)
            {
                drawingContext.DrawLine(pen, points[index - 1], points[index]);
            }

            foreach (var point in points)
            {
                drawingContext.DrawEllipse(brush, null, point, 3.5, 3.5);
            }
        }
    }

    private void DrawText(DrawingContext drawingContext, string text, Point anchor, TextAlignment alignment, bool centerVertically)
    {
        var formatted = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 11, Foreground, VisualTreeHelper.GetDpi(this).PixelsPerDip) { TextAlignment = alignment };
        drawingContext.DrawText(formatted, new Point(anchor.X, centerVertically ? anchor.Y - formatted.Height / 2 : anchor.Y));
    }
}
