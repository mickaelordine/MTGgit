using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace CommanderDeckBuilder.UI;

/// \brief Paints a tag with its color: values are the tag and the tag-to-color map (DeckZonesViewModel.TagColors).
public sealed class TagColorConverter : IMultiValueConverter
{
    private readonly Dictionary<string, SolidColorBrush> _brushes = new(StringComparer.OrdinalIgnoreCase);

    /// \brief Returns the tag's brush, transparent when the tag has no color (yet).
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values is [string tag, IReadOnlyDictionary<string, string> colors, ..] && colors.TryGetValue(tag, out var color))
        {
            return BrushFor(color);
        }

        return Brushes.Transparent;
    }

    /// \brief One way only.
    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private SolidColorBrush BrushFor(string color)
    {
        if (!_brushes.TryGetValue(color, out var brush))
        {
            brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            brush.Freeze();
            _brushes[color] = brush;
        }

        return brush;
    }
}
