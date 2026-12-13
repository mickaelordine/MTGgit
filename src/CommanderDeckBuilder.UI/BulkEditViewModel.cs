using System.Collections.ObjectModel;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The "Bulk edit" dialog: one zone of the open deck as text. Deleting lines or lowering quantities removes
/// cards; new lines (e.g. pasted from EDHREC) and raised quantities add them, a card written again gets one more copy.
/// \details A clean edit closes the dialog; a line it cannot use is listed, nothing changes and the dialog stays open.
public sealed partial class BulkEditViewModel : ObservableObject
{
    private readonly DeckImportService _importer;
    private readonly DeckSession _session;

    /// \brief Creates the dialog.
    /// \param importer Looks the new cards up in the catalog.
    /// \param session Holds (and saves) the open deck.
    public BulkEditViewModel(DeckImportService importer, DeckSession session)
    {
        ArgumentNullException.ThrowIfNull(importer);
        ArgumentNullException.ThrowIfNull(session);
        _importer = importer;
        _session = session;
    }

    /// \brief Raised when the edit was applied without problems: the dialog can close.
    public event EventHandler? Done;

    /// \brief Gets the zone being edited.
    [ObservableProperty]
    private DeckZone _zone = DeckZone.Mainboard;

    /// \brief Gets or sets the zone's cards as text, one line per card.
    [ObservableProperty]
    private string _text = string.Empty;

    /// \brief Gets the outcome of the last apply.
    [ObservableProperty]
    private string? _summary;

    /// \brief Gets the lines that stopped the edit ("Line 2: Unknown card: Bananas.").
    public ObservableCollection<string> Problems { get; } = [];

    /// \brief Shows a zone of the open deck as text.
    /// \param zone The zone (Mainboard, Sideboard or Considering).
    public void Open(DeckZone zone)
    {
        Zone = zone;
        Text = _session.Deck is { } deck ? DeckZoneText.Write(deck, zone) : string.Empty;
        Summary = null;
        Problems.Clear();
    }

    [RelayCommand]
    private async Task ApplyAsync()
    {
        Problems.Clear();
        if (_session.Deck is not { } deck)
        {
            return;
        }

        var edit = await DeckZoneText.ReadAsync(deck, Zone, Text, _importer);
        DeckBulkEditResult? result = null;
        _session.Edit(open => result = DeckZoneText.Apply(open, Zone, edit));
        foreach (var problem in result!.Problems)
        {
            Problems.Add(problem.LineNumber > 0 ? $"Line {problem.LineNumber}: {problem.Message}" : problem.Message);
        }

        if (Problems.Count > 0)
        {
            Summary = "Nothing was changed. Fix these lines:";
            return;
        }

        Summary = $"Added {Cards(result.CardsAdded)}, removed {Cards(result.CardsRemoved)}.";
        Done?.Invoke(this, EventArgs.Empty);
    }

    private static string Cards(int count) => $"{count} card{(count == 1 ? string.Empty : "s")}";
}
