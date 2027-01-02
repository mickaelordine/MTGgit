using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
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

    /// \brief A click anywhere but on a change, on the card preview itself or on a scroll bar closes the preview.
    private void History_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is HistoryViewModel { SelectedChange: not null } history
            && !ElementTree.IsWithin(e.OriginalSource as DependencyObject, element =>
                ReferenceEquals(element, PreviewPanel) || element is ScrollBar or ListBoxItem { DataContext: DiffRowViewModel }))
        {
            history.ClosePreviewCommand.Execute(null);
        }
    }
}
