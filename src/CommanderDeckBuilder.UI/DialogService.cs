using System.Windows.Threading;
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

    /// \brief Shows the bulk-edit dialog until the user closes it (or it closes itself after a clean edit).
    /// \param dialog The dialog view model, opened on its zone.
    void ShowBulkEdit(BulkEditViewModel dialog);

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

/// \brief Shows the dialogs inside the main window (DialogHost overlay) and waits for them like ShowDialog does.
public sealed class DialogService : IDialogService
{
    private readonly DialogHost _host;

    /// \brief Creates the service.
    /// \param host The overlay stack of the main window.
    public DialogService(DialogHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
    }

    /// <inheritdoc />
    public bool ShowPrintingSelector(PrintingSelectorViewModel selector) =>
        ShowModal($"Choose a printing – {selector.CardName}", new PrintingSelectorView { DataContext = selector });

    /// <inheritdoc />
    public bool ShowNewDeck(NewDeckViewModel dialog) =>
        ShowModal("Create a new deck", new NewDeckView { DataContext = dialog });

    /// <inheritdoc />
    public void ShowImportDeck(ImportDeckViewModel dialog) =>
        ShowModal("Import a deck", new ImportDeckView { DataContext = dialog }, frame => dialog.Done += (_, _) => _host.Close(frame, true));

    /// <inheritdoc />
    public void ShowBulkEdit(BulkEditViewModel dialog) =>
        ShowModal($"Bulk edit – {dialog.Zone}", new BulkEditView { DataContext = dialog }, frame => dialog.Done += (_, _) => _host.Close(frame, true));

    /// <inheritdoc />
    public void ShowExportDeck(ExportDeckViewModel dialog) =>
        ShowModal("Export the deck", new ExportDeckView { DataContext = dialog });

    /// <inheritdoc />
    public void ShowHistory(HistoryViewModel history) =>
        ShowModal("Deck history", new HistoryView { DataContext = history });

    /// <inheritdoc />
    public bool Confirm(string title, string message) => ShowModal(title, new ConfirmView(message));

    /// <inheritdoc />
    public string? AskText(string title, string initialText)
    {
        var view = new TextPromptView(initialText);
        return ShowModal(title, view) ? view.Text : null;
    }

    /// <inheritdoc />
    public FolderChoice? ChooseFolder(string title, IReadOnlyList<FolderChoice> choices)
    {
        var view = new ChooseFolderView(choices);
        return ShowModal(title, view) ? view.Choice : null;
    }

    /// \brief Shows the view over the main window and runs a nested dispatcher loop until it closes (like ShowDialog).
    private bool ShowModal(string title, FrameworkElement view, Action<DialogFrame>? opened = null)
    {
        var loop = new DispatcherFrame();
        var frame = _host.Open(title, view, () => loop.Continue = false);
        opened?.Invoke(frame);
        Dispatcher.PushFrame(loop);
        return frame.Result;
    }
}
