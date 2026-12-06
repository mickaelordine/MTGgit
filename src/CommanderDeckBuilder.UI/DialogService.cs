using System.Windows;

namespace CommanderDeckBuilder.UI;

/// \brief Opens the editor's modal dialogs; view models depend on this instead of on windows.
public interface IDialogService
{
    /// \brief Shows the printing selector modally.
    /// \param selector The loaded selector.
    /// \return True when the user confirmed a printing.
    bool ShowPrintingSelector(PrintingSelectorViewModel selector);

    /// \brief Shows the "Create a new deck" dialog modally.
    /// \param dialog The dialog view model.
    /// \return True when the user confirmed the creation.
    bool ShowNewDeck(NewDeckViewModel dialog);

    /// \brief Asks for one line of text.
    /// \param title The question (window title).
    /// \param initialText The text the box starts with.
    /// \return The typed text, or null when cancelled.
    string? AskText(string title, string initialText);

    /// \brief Asks for a destination folder.
    /// \param title The question (window title).
    /// \param choices The destinations.
    /// \return The chosen destination, or null when cancelled.
    FolderChoice? ChooseFolder(string title, IReadOnlyList<FolderChoice> choices);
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

    /// <inheritdoc />
    public bool ShowNewDeck(NewDeckViewModel dialog)
    {
        var window = new NewDeckWindow
        {
            DataContext = dialog,
            Owner = Application.Current?.MainWindow,
        };
        return window.ShowDialog() == true;
    }

    /// <inheritdoc />
    public string? AskText(string title, string initialText)
    {
        var window = new TextPromptWindow(title, initialText) { Owner = Application.Current?.MainWindow };
        return window.ShowDialog() == true ? window.Text : null;
    }

    /// <inheritdoc />
    public FolderChoice? ChooseFolder(string title, IReadOnlyList<FolderChoice> choices)
    {
        var window = new ChooseFolderWindow(title, choices) { Owner = Application.Current?.MainWindow };
        return window.ShowDialog() == true ? window.Choice : null;
    }
}
