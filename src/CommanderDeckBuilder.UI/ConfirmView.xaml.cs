using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CommanderDeckBuilder.UI;

/// \brief Yes/no confirmation before a destructive action, shown inside the main window.
public partial class ConfirmView : UserControl
{
    /// \brief Initializes the view.
    /// \param message The warning to confirm.
    public ConfirmView(string message)
    {
        InitializeComponent();
        Message.Text = message;
    }
}
