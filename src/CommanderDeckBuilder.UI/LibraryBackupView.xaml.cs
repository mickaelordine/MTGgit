using System.Windows.Controls;

namespace CommanderDeckBuilder.UI;

/// \brief Export, restore and automatic copies of the library (bound to LibraryBackupViewModel), shown inside the main window.
public partial class LibraryBackupView : UserControl
{
    /// \brief Initializes the view.
    public LibraryBackupView()
    {
        InitializeComponent();
    }
}
