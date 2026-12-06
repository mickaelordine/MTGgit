using System.Windows;

namespace CommanderDeckBuilder.UI;

/// \brief Modal window choosing a destination folder ("Move to…").
public partial class ChooseFolderWindow : Window
{
    /// \brief Initializes the window.
    /// \param title The window title.
    /// \param choices The destinations; the first one starts selected.
    public ChooseFolderWindow(string title, IReadOnlyList<FolderChoice> choices)
    {
        InitializeComponent();
        Title = title;
        Choices.ItemsSource = choices;
        Choices.SelectedIndex = 0;
    }

    /// \brief Gets the chosen destination.
    public FolderChoice? Choice => Choices.SelectedItem as FolderChoice;

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
