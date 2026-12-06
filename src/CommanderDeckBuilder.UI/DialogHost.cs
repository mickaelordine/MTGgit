using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CommanderDeckBuilder.UI;

/// \brief One dialog shown inside the main window.
public sealed class DialogFrame
{
    internal DialogFrame(string title, object content, Action? closed)
    {
        Title = title;
        Content = content;
        Closed = closed;
    }

    /// \brief Gets the title shown above the dialog.
    public string Title { get; }

    /// \brief Gets the dialog view.
    public object Content { get; }

    /// \brief Gets whether the dialog was accepted (false when cancelled or still open).
    public bool Result { get; internal set; }

    internal Action? Closed { get; }
}

/// \brief The stack of dialogs shown over the main window (the top one is active); replaces separate OS windows.
public sealed partial class DialogHost : ObservableObject
{
    /// \brief Gets the open dialogs, bottom first.
    public ObservableCollection<DialogFrame> Frames { get; } = [];

    /// \brief Gets the active dialog, or null.
    public DialogFrame? Top => Frames.Count == 0 ? null : Frames[^1];

    /// \brief Gets whether a dialog is open.
    public bool IsOpen => Frames.Count > 0;

    /// \brief Shows a dialog on top of the others.
    /// \param title The title.
    /// \param content The view.
    /// \param closed Called once when the dialog closes.
    /// \return The dialog.
    public DialogFrame Open(string title, object content, Action? closed = null)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(content);
        var frame = new DialogFrame(title, content, closed);
        Frames.Add(frame);
        Notify();
        return frame;
    }

    /// \brief Closes a dialog with its result; closing it again does nothing.
    public void Close(DialogFrame frame, bool result)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (!Frames.Remove(frame))
        {
            return;
        }

        frame.Result = result;
        Notify();
        frame.Closed?.Invoke();
    }

    private void Notify()
    {
        OnPropertyChanged(nameof(Top));
        OnPropertyChanged(nameof(IsOpen));
    }
}
