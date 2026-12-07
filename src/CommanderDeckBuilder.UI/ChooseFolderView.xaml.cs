using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CommanderDeckBuilder.UI;

/// \brief Destination folder chooser, shown inside the main window.
public partial class ChooseFolderView : UserControl
{
    /// \brief Initializes the view.
    /// \param choices The destinations; the first one is selected.
    public ChooseFolderView(IReadOnlyList<FolderChoice> choices)
    {
        InitializeComponent();
        Choices.ItemsSource = choices;
        Choices.SelectedIndex = 0;
    }

    /// \brief Gets the chosen destination.
    public FolderChoice? Choice => Choices.SelectedItem as FolderChoice;

    /// \brief A double-click on a destination confirms it.
    private void Choices_MouseDoubleClick(object sender, MouseButtonEventArgs e) => DialogCommands.Accept.Execute(null, this);
}
