using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The "Export deck" dialog: the open deck as Moxfield text (default) or plain text, with a Copy button.
public sealed partial class ExportDeckViewModel : ObservableObject
{
    private readonly DeckExportService _exporter;
    private readonly DeckSession _session;
    private readonly IClipboard _clipboard;

    /// \brief Creates the dialog.
    /// \param exporter Writes the deck text.
    /// \param session Holds the open deck.
    /// \param clipboard Receives the copied text.
    public ExportDeckViewModel(DeckExportService exporter, DeckSession session, IClipboard clipboard)
    {
        ArgumentNullException.ThrowIfNull(exporter);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(clipboard);
        _exporter = exporter;
        _session = session;
        _clipboard = clipboard;
    }

    /// \brief Gets or sets whether the plain-text format is shown instead of Moxfield.
    [ObservableProperty]
    private bool _isPlainText;

    /// \brief Gets the exported text.
    [ObservableProperty]
    private string _text = string.Empty;

    /// \brief Gets a short confirmation (e.g. after Copy).
    [ObservableProperty]
    private string? _status;

    /// \brief Gets the text refresh started by the last format change.
    public Task CurrentRefresh { get; private set; } = Task.CompletedTask;

    /// \brief Writes the open deck in the chosen format.
    public async Task RefreshAsync()
    {
        if (_session.Deck is not { } deck)
        {
            Text = string.Empty;
            return;
        }

        Text = IsPlainText ? _exporter.ToPlainText(deck) : await _exporter.ToMoxfieldAsync(deck);
        Status = null;
    }

    partial void OnIsPlainTextChanged(bool value) => CurrentRefresh = RefreshAsync();

    [RelayCommand]
    private void Copy()
    {
        _clipboard.SetText(Text);
        Status = "Copied to the clipboard.";
    }
}

/// \brief The system clipboard (an interface so view models stay testable).
public interface IClipboard
{
    /// \brief Puts text on the clipboard.
    /// \param text The text.
    void SetText(string text);
}

/// \brief The WPF clipboard.
public sealed class WpfClipboard : IClipboard
{
    /// <inheritdoc />
    public void SetText(string text) => System.Windows.Clipboard.SetText(text);
}
