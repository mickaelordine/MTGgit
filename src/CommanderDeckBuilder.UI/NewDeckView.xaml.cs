using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CommanderDeckBuilder.UI;

/// \brief New-deck dialog (bound to NewDeckViewModel), shown inside the main window.
public partial class NewDeckView : UserControl
{
    /// \brief Initializes the view.
    public NewDeckView()
    {
        InitializeComponent();
    }
}
