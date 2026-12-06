using System.Windows;
using System.Windows.Input;

namespace CommanderDeckBuilder.UI;

/// \brief Modal window of the deck history (bound to HistoryViewModel).
public partial class HistoryWindow : Window
{
    /// \brief Initializes the window.
    public HistoryWindow()
    {
        InitializeComponent();
    }

    /// \brief Loads the old/new printing images of the hovered diff row.
    private void OnDiffRowMouseEnter(object sender, MouseEventArgs e) =>
        ((HistoryViewModel)DataContext).PreviewPrintingsCommand.Execute(((FrameworkElement)sender).DataContext);
}
