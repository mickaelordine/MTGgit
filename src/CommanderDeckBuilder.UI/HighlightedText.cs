using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.UI;

/// \brief Draws a card name in a TextBlock with the words of a query highlighted (Find in deck, see CardNameFind).
/// \details Set Text instead of TextBlock.Text; the highlight colors come from the theme (FindHighlightBrush,
///          FindHighlightForegroundBrush).
public static class HighlightedText
{
    /// \brief The text to draw.
    public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached(
        "Text", typeof(string), typeof(HighlightedText), new PropertyMetadata(null, OnChanged));

    /// \brief The words to highlight (empty: none).
    public static readonly DependencyProperty QueryProperty = DependencyProperty.RegisterAttached(
        "Query", typeof(string), typeof(HighlightedText), new PropertyMetadata(null, OnChanged));

    /// \brief Gets the text drawn by a TextBlock.
    /// \param element The TextBlock.
    public static string? GetText(DependencyObject element) => (string?)element.GetValue(TextProperty);

    /// \brief Sets the text drawn by a TextBlock.
    /// \param element The TextBlock.
    /// \param value The text.
    public static void SetText(DependencyObject element, string? value) => element.SetValue(TextProperty, value);

    /// \brief Gets the words a TextBlock highlights.
    /// \param element The TextBlock.
    public static string? GetQuery(DependencyObject element) => (string?)element.GetValue(QueryProperty);

    /// \brief Sets the words a TextBlock highlights.
    /// \param element The TextBlock.
    /// \param value The words.
    public static void SetQuery(DependencyObject element, string? value) => element.SetValue(QueryProperty, value);

    private static void OnChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not TextBlock text)
        {
            return;
        }

        text.Inlines.Clear();
        foreach (var part in CardNameFind.Highlight(GetText(text) ?? string.Empty, GetQuery(text) ?? string.Empty))
        {
            var run = new Run(part.Text);
            text.Inlines.Add(run);
            if (part.IsMatch)
            {
                run.SetResourceReference(TextElement.BackgroundProperty, "FindHighlightBrush");
                run.SetResourceReference(TextElement.ForegroundProperty, "FindHighlightForegroundBrush");
            }
        }
    }
}
