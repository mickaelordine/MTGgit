using System.Globalization;
using System.Windows.Data;

namespace CommanderDeckBuilder.UI;

/// \brief MultiBinding converter: true when the first value (a string) is in the second (a set of strings).
/// \details Used to light up deck rows whose card is new since the last commit.
public sealed class SetContainsConverter : IMultiValueConverter
{
    /// <inheritdoc />
    public object Convert(object?[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values is [string item, IReadOnlySet<string> set] && set.Contains(item);

    /// <inheritdoc />
    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
