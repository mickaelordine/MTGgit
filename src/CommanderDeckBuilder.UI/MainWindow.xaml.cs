using System.Windows;
using System.Windows.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The only window: the shell pages, the footer and the in-window dialogs.
public partial class MainWindow : Window
{
    private readonly DialogHost _dialogs;

    /// \brief Initializes the window.
    /// \param shell The shell (pages and footer).
    /// \param dialogs The dialogs shown over the pages.
    public MainWindow(ShellViewModel shell, DialogHost dialogs)
    {
        ArgumentNullException.ThrowIfNull(dialogs);
        InitializeComponent();
        DataContext = shell;
        _dialogs = dialogs;
        DialogLayer.DataContext = dialogs;
        CommandBindings.Add(new CommandBinding(DialogCommands.Accept, (_, e) => CloseDialog(e, true)));
        CommandBindings.Add(new CommandBinding(DialogCommands.Cancel, (_, e) => CloseDialog(e, false)));
        PreviewKeyDown += OnPreviewKeyDown;
    }

    private void CloseDialog(ExecutedRoutedEventArgs e, bool result)
    {
        if (DialogCommands.FrameOf(e.OriginalSource as DependencyObject) is { } frame)
        {
            _dialogs.Close(frame, result);
        }
    }

    /// \brief Esc cancels the active dialog.
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _dialogs.Top is { } top)
        {
            _dialogs.Close(top, false);
            e.Handled = true;
        }
    }

    /// \brief A dialog that appears takes the keyboard focus.
    private void DialogFrame_Loaded(object sender, RoutedEventArgs e) =>
        ((FrameworkElement)sender).MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
}
