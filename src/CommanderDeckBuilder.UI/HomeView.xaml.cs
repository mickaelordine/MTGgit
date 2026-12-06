using System.Windows.Controls;

namespace CommanderDeckBuilder.UI;

/// \brief The Home page: the deck library.
public partial class HomeView : UserControl
{
    /// \brief Initializes the view; its data context is the HomeViewModel.
    public HomeView()
    {
        InitializeComponent();
    }
}
