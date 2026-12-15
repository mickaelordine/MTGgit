using System.Globalization;
using System.Windows.Data;
using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.UI;

/// \brief MultiBinding converter: how the first value (a deck entry) changed according to the second (the changed entries).
/// \details Gives the EntryChange, or null for an unchanged entry; used to color the rows changed since the last commit.
public sealed class EntryChangeConverter : IMultiValueConverter
{
    /// <inheritdoc />
    public object? Convert(object?[] values, Type targetType, object? parameter, CultureInfo culture) =>
        values is [DeckCardEntry entry, IReadOnlyDictionary<DeckCardEntry, EntryChange> changes] && changes.TryGetValue(entry, out var change)
            ? change
            : null;

    /// <inheritdoc />
    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
