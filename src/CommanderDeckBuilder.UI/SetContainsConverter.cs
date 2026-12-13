using System.Globalization;
using System.Windows.Data;
using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.UI;

/// \brief MultiBinding converter: true when the first value (a deck entry) is in the second (a set of entries).
/// \details Used to light up deck rows whose card changed since the last commit.
public sealed class SetContainsConverter : IMultiValueConverter
{
    /// <inheritdoc />
    public object Convert(object?[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values is [DeckCardEntry entry, IReadOnlySet<DeckCardEntry> set] && set.Contains(entry);

    /// <inheritdoc />
    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
