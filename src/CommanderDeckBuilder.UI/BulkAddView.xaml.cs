using System.Windows.Controls;

namespace CommanderDeckBuilder.UI;

/// \brief The bulk-add dialog (paste a list into one zone); its data context is a BulkAddViewModel.
public partial class BulkAddView : UserControl
{
    /// \brief Initializes the view.
    public BulkAddView()
    {
        InitializeComponent();
    }
}
