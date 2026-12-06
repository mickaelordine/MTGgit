using System.Windows;

namespace CommanderDeckBuilder.UI;

/// \brief Modal window to create a deck: Commander(s) and name.
public partial class NewDeckWindow : Window
{
    /// \brief Initializes the window.
    public NewDeckWindow()
    {
        InitializeComponent();
    }

    /// \brief Closes the dialog as confirmed.
    private void Create_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
