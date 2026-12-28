using CommunityToolkit.Mvvm.ComponentModel;

namespace CommanderDeckBuilder.UI;

/// \brief The Notes section after Info: free personal notes about the open deck, saved as they are typed.
/// \details The notes are library data: writing them never makes the deck dirty and is never committed.
public sealed partial class DeckNotesViewModel : ObservableObject
{
    private readonly DeckSession _session;
    private bool _showingSessionNotes;

    /// \brief Creates the Notes section.
    /// \param session The open-deck session.
    public DeckNotesViewModel(DeckSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        _session.Changed += (_, _) => ShowSessionNotes();
        ShowSessionNotes();
    }

    /// \brief Gets the section name shown in the switcher.
    public string Name => "Notes";

    /// \brief Gets the switcher tool tip.
    public string Title => "Your personal notes about the deck";

    /// \brief Gets no card count: the switcher shows no badge for this section.
    public int? CardCount => null;

    /// \brief Gets the save started by the latest change of the text (completed when idle).
    public Task Update { get; private set; } = Task.CompletedTask;

    /// \brief Gets or sets the notes of the open deck; a change is saved right away.
    [ObservableProperty]
    private string _text = string.Empty;

    partial void OnTextChanged(string value)
    {
        if (!_showingSessionNotes && _session.DeckId is not null)
        {
            Update = _session.ChangeNotesAsync(value ?? string.Empty);
        }
    }

    /// \brief Shows the notes of the deck just opened (or none once it is closed), without saving them again.
    private void ShowSessionNotes()
    {
        if (Text == _session.Notes)
        {
            return;
        }

        _showingSessionNotes = true;
        try
        {
            Text = _session.Notes;
        }
        finally
        {
            _showingSessionNotes = false;
        }
    }
}
