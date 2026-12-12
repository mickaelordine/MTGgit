using System.Globalization;
using System.Windows.Data;

namespace CommanderDeckBuilder.UI;

/// \brief MultiBinding converter: true when the two values are the same object (not null).
/// \details Used to outline the deck row of the current Find in deck match.
public sealed class SameObjectConverter : IMultiValueConverter
{
    /// <inheritdoc />
    public object Convert(object?[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values is [{ } first, { } second] && ReferenceEquals(first, second);

    /// <inheritdoc />
    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
