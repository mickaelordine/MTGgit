using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CommanderDeckBuilder.UI;

/// \brief Export dialog (bound to ExportDeckViewModel), shown inside the main window.
public partial class ExportDeckView : UserControl
{
    /// \brief Initializes the view.
    public ExportDeckView()
    {
        InitializeComponent();
    }
}
