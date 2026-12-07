using System.Collections.ObjectModel;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The "Bulk add" dialog: paste a plain-text list (e.g. from EDHREC) to fill one zone of the open deck.
/// \details A list added without problems closes the dialog; skipped lines are listed and the dialog stays open.
public sealed partial class BulkAddViewModel : ObservableObject
{
    private readonly DeckImportService _importer;
    private readonly DeckSession _session;

    /// \brief Creates the dialog.
    /// \param importer Reads the list and looks the cards up.
    /// \param session Holds (and saves) the open deck.
    public BulkAddViewModel(DeckImportService importer, DeckSession session)
    {
        ArgumentNullException.ThrowIfNull(importer);
        ArgumentNullException.ThrowIfNull(session);
        _importer = importer;
        _session = session;
    }

    /// \brief Raised when the list was added without problems: the dialog can close.
    public event EventHandler? Done;

    /// \brief Gets or sets the zone the cards go to.
    [ObservableProperty]
    private DeckZone _zone = DeckZone.Mainboard;

    /// \brief Gets or sets the pasted list.
    [ObservableProperty]
    private string _text = string.Empty;

    /// \brief Gets the outcome of the last add, or a hint.
    [ObservableProperty]
    private string? _summary;

    /// \brief Gets the skipped lines ("Line 2: Unknown card: Bananas.").
    public ObservableCollection<string> Problems { get; } = [];

    [RelayCommand]
    private async Task AddAsync()
    {
        Problems.Clear();
        if (string.IsNullOrWhiteSpace(Text))
        {
            Summary = "Paste a card list first.";
            return;
        }

        var resolution = await _importer.ResolveAsync(Text);
        DeckBulkAddResult? result = null;
        _session.Edit(deck => result = DeckImportService.AddTo(deck, resolution, Zone));
        foreach (var problem in result!.Problems)
        {
            Problems.Add(problem.LineNumber > 0 ? $"Line {problem.LineNumber}: {problem.Message}" : problem.Message);
        }

        var added = $"Added {result.CardsAdded} card{(result.CardsAdded == 1 ? string.Empty : "s")}.";
        Summary = Problems.Count == 0 ? added : $"{added} These lines were skipped:";
        if (Problems.Count == 0)
        {
            Done?.Invoke(this, EventArgs.Empty);
        }
    }
}
