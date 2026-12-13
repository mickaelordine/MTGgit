using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.UI;

/// \brief Paints a card's color identity: its mana color, gray when colorless, one equal band per color (WUBRG order,
/// top to bottom) when multicolored. Used by the stripe on the left of every card row.
public sealed class CardIdentityBrushConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var colors = value is ColorIdentity identity ? identity.ColorsInWubrgOrder() : [];
        Brush brush = colors.Count switch
        {
            0 => new SolidColorBrush(ManaColorBrushConverter.ColorOf('C')),
            1 => new SolidColorBrush(IdentityPalette.ManaColor(colors[0])),
            _ => Bands(colors),
        };
        brush.Freeze();
        return brush;
    }

    /// <inheritdoc />
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static LinearGradientBrush Bands(IReadOnlyList<char> colors)
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1) };
        for (var index = 0; index < colors.Count; index++)
        {
            var color = IdentityPalette.ManaColor(colors[index]);
            brush.GradientStops.Add(new GradientStop(color, (double)index / colors.Count));
            brush.GradientStops.Add(new GradientStop(color, (double)(index + 1) / colors.Count));
        }

        return brush;
    }
}
