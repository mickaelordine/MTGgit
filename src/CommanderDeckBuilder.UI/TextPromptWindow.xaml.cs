using System.Windows;

namespace CommanderDeckBuilder.UI;

/// \brief Modal window asking for one line of text (e.g. a folder name).
public partial class TextPromptWindow : Window
{
    /// \brief Initializes the window.
    /// \param title The window title.
    /// \param initialText The text shown selected in the box.
    public TextPromptWindow(string title, string initialText)
    {
        InitializeComponent();
        Title = title;
        Input.Text = initialText;
        Loaded += (_, _) =>
        {
            Input.SelectAll();
            Input.Focus();
        };
    }

    /// \brief Gets the typed text.
    public string Text => Input.Text;

    private void Ok_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
