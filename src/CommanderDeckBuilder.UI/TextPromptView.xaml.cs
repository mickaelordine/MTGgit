using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CommanderDeckBuilder.UI;

/// \brief One-line text prompt, shown inside the main window.
public partial class TextPromptView : UserControl
{
    /// \brief Initializes the view with the text selected and focused.
    /// \param initialText The text shown at first.
    public TextPromptView(string initialText)
    {
        InitializeComponent();
        Input.Text = initialText;
        Loaded += (_, _) =>
        {
            Input.SelectAll();
            Input.Focus();
        };
    }

    /// \brief Gets the typed text.
    public string Text => Input.Text;
}
