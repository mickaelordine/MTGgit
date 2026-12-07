using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CommanderDeckBuilder.UI;

/// \brief Deck history (bound to HistoryViewModel), shown inside the main window.
public partial class HistoryView : UserControl
{
    /// \brief Initializes the view.
    public HistoryView()
    {
        InitializeComponent();
    }

    /// \brief Loads the old/new printing images of the hovered diff row.
    private void OnDiffRowMouseEnter(object sender, MouseEventArgs e) =>
        ((HistoryViewModel)DataContext).PreviewPrintingsCommand.Execute(((FrameworkElement)sender).DataContext);
}
