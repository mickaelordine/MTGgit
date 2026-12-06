using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CommanderDeckBuilder.UI;

/// \brief Printing selector (bound to PrintingSelectorViewModel), shown inside the main window.
public partial class PrintingSelectorView : UserControl
{
    /// \brief Initializes the view.
    public PrintingSelectorView()
    {
        InitializeComponent();
    }
}
