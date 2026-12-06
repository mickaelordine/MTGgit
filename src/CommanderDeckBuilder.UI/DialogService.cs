using System.Windows;

namespace CommanderDeckBuilder.UI;

/// \brief Opens the editor's modal dialogs; view models depend on this instead of on windows.
public interface IDialogService
{
    /// \brief Shows the printing selector modally.
    /// \param selector The loaded selector.
    /// \return True when the user confirmed a printing.
    bool ShowPrintingSelector(PrintingSelectorViewModel selector);
}

/// \brief Opens the dialogs as WPF windows owned by the main window.
public sealed class DialogService : IDialogService
{
    /// <inheritdoc />
    public bool ShowPrintingSelector(PrintingSelectorViewModel selector)
    {
        var window = new PrintingSelectorWindow
        {
            DataContext = selector,
            Owner = Application.Current?.MainWindow,
        };
        return window.ShowDialog() == true;
    }
}
