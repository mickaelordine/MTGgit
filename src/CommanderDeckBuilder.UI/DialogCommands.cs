using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace CommanderDeckBuilder.UI;

/// \brief The buttons of an in-window dialog close it through these commands (handled by the main window).
public static class DialogCommands
{
    /// \brief Closes the dialog accepting it (OK, Create, Confirm…).
    public static readonly RoutedUICommand Accept = new("Accept", nameof(Accept), typeof(DialogCommands));

    /// \brief Closes the dialog without accepting it (Cancel, Close, Esc).
    public static readonly RoutedUICommand Cancel = new("Cancel", nameof(Cancel), typeof(DialogCommands));

    /// \brief Finds the dialog an element belongs to: the nearest ancestor whose Tag is the DialogFrame.
    /// \param element An element inside a dialog (e.g. the clicked button).
    /// \return The dialog, or null outside dialogs.
    public static DialogFrame? FrameOf(DependencyObject? element)
    {
        for (var current = element; current is not null; current = ParentOf(current))
        {
            if (current is FrameworkElement { Tag: DialogFrame frame })
            {
                return frame;
            }
        }

        return null;
    }

    private static DependencyObject? ParentOf(DependencyObject element) =>
        (element is Visual ? VisualTreeHelper.GetParent(element) : null) ?? LogicalTreeHelper.GetParent(element);
}
