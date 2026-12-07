using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CommanderDeckBuilder.UI;

/// \brief Import dialog (bound to ImportDeckViewModel), shown inside the main window.
public partial class ImportDeckView : UserControl
{
    /// \brief Initializes the view.
    public ImportDeckView()
    {
        InitializeComponent();
    }
}
