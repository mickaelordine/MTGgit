using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace CommanderDeckBuilder.UI;

/// \brief Turns a WUBRG color symbol into its mana-pip brush (the identity palette's hue).
public sealed class ManaColorBrushConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var brush = new SolidColorBrush(value is char color ? IdentityPalette.ManaColor(color) : Colors.Transparent);
        brush.Freeze();
        return brush;
    }

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
