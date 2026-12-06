using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The deck builder page (header, search, preview, zones).
public partial class DeckBuilderView : UserControl
{
    /// \brief Initializes the view; its data context is the MainWindowViewModel (builder).
    public DeckBuilderView()
    {
        InitializeComponent();
    }

    private MainWindowViewModel Builder => (MainWindowViewModel)DataContext;

    /// \brief Forwards hovering a search result to the preview panel (WPF has no command for MouseEnter).
    private void SearchResult_MouseEnter(object sender, MouseEventArgs e) =>
        Builder.Preview.ShowSearchResultCommand.Execute(((FrameworkElement)sender).DataContext);

    /// \brief Forwards hovering a deck entry to the preview panel.
    private void DeckEntry_MouseEnter(object sender, MouseEventArgs e) =>
        Builder.Preview.ShowEntryCommand.Execute(((FrameworkElement)sender).DataContext);
}
