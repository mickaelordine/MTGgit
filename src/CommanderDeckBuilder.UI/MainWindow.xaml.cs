using System.Windows;
using System.Windows.Input;

namespace CommanderDeckBuilder.UI;

/// \brief Represents the main WPF application window.
public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;

    /// \brief Initializes the window and assigns its view model as data context.
    /// \param viewModel The view model presented by the window.
    public MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    /// \brief Forwards hovering a search result to the preview panel (WPF has no command for MouseEnter).
    private void SearchResult_MouseEnter(object sender, MouseEventArgs e) =>
        _viewModel.Preview.ShowSearchResultCommand.Execute(((FrameworkElement)sender).DataContext);

    /// \brief Forwards hovering a deck entry to the preview panel.
    private void DeckEntry_MouseEnter(object sender, MouseEventArgs e) =>
        _viewModel.Preview.ShowEntryCommand.Execute(((FrameworkElement)sender).DataContext);
}
