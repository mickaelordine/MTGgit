using System.Windows.Controls;

namespace CommanderDeckBuilder.UI;

/// \brief The Hidden Gems page: underrated cards picked by the maintainer, by category.
public partial class HiddenGemsView : UserControl
{
    /// \brief Initializes the view; its data context is the HiddenGemsViewModel.
    public HiddenGemsView()
    {
        InitializeComponent();
    }
}
