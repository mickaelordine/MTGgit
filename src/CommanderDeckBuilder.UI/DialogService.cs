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

    /// \brief Shows the import dialog until the user closes it (or it closes itself after a clean import).
    /// \param dialog The dialog view model.
    void ShowImportDeck(ImportDeckViewModel dialog);

    /// \brief Shows the export dialog.
    /// \param dialog The dialog view model (already filled).
    void ShowExportDeck(ExportDeckViewModel dialog);

    /// \brief Asks for a destination folder.
    /// \param title The question (window title).
    /// \param choices The destinations.
    /// \return The chosen destination, or null when cancelled.
    FolderChoice? ChooseFolder(string title, IReadOnlyList<FolderChoice> choices);

    /// \brief Shows the deck history window (modal).
    /// \param history The history view model, already loaded.
    void ShowHistory(HistoryViewModel history);

    /// \brief Asks a yes/no confirmation before a destructive action.
    /// \param title The window title.
    /// \param message The warning.
    /// \return True when the user confirmed.
    bool Confirm(string title, string message);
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
    public void ShowImportDeck(ImportDeckViewModel dialog)
    {
        var window = new ImportDeckWindow { DataContext = dialog, Owner = Application.Current?.MainWindow };
        dialog.Done += (_, _) => window.Close();
        window.ShowDialog();
    }

    /// <inheritdoc />
    public void ShowExportDeck(ExportDeckViewModel dialog)
    {
        var window = new ExportDeckWindow { DataContext = dialog, Owner = Application.Current?.MainWindow };
        window.ShowDialog();
    }

    /// <inheritdoc />
    public void ShowHistory(HistoryViewModel history)
    {
        var window = new HistoryWindow { DataContext = history, Owner = Application.Current?.MainWindow };
        window.ShowDialog();
    }

    /// <inheritdoc />
    public bool Confirm(string title, string message)
    {
        var owner = Application.Current?.MainWindow;
        var answer = owner is null
            ? MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No)
            : MessageBox.Show(owner, message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        return answer == MessageBoxResult.Yes;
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
