using System.Windows.Controls;

namespace CommanderDeckBuilder.UI;

/// \brief The bulk-edit dialog (delete lines to remove cards of one zone); its data context is a BulkEditViewModel.
public partial class BulkEditView : UserControl
{
    /// \brief Initializes the view.
    public BulkEditView()
    {
        InitializeComponent();
    }
}
