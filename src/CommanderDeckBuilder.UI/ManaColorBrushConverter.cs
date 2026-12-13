using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace CommanderDeckBuilder.UI;

/// \brief Turns a WUBRG color symbol (or C for colorless) into its mana-pip brush (the identity palette's hue).
public sealed class ManaColorBrushConverter : IValueConverter
{
    /// \brief The colorless gray of the Info charts.
    private static readonly Color ColorlessGray = Color.FromRgb(0x9E, 0x9E, 0xA3);

    /// \brief Gets the color of a mana symbol: a WUBRG hue, or gray for C (colorless).
    /// \param color W, U, B, R, G or C.
    /// \return The color.
    public static Color ColorOf(char color) => char.ToUpperInvariant(color) == 'C' ? ColorlessGray : IdentityPalette.ManaColor(color);

    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var brush = new SolidColorBrush(value is char color ? ColorOf(color) : Colors.Transparent);
        brush.Freeze();
        return brush;
    }

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
