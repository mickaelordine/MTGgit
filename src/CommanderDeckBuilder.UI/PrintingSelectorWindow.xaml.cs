using System.Windows;

namespace CommanderDeckBuilder.UI;

/// \brief Modal window listing the printings of a card with their images.
public partial class PrintingSelectorWindow : Window
{
    /// \brief Initializes the window.
    public PrintingSelectorWindow()
    {
        InitializeComponent();
    }

    /// \brief Closes the dialog as confirmed.
    private void Confirm_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
