using System.Windows;

namespace CommanderDeckBuilder.UI;

/// \brief Represents the main WPF application window: it shows the shell's current page.
public partial class MainWindow : Window
{
    /// \brief Initializes the window and assigns the shell as data context.
    /// \param shell The shell view model (Home or deck builder).
    public MainWindow(ShellViewModel shell)
    {
        InitializeComponent();
        DataContext = shell;
    }
}
