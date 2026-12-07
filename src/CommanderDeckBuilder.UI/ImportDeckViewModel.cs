using System.Collections.ObjectModel;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The "Import deck" dialog: paste a plain-text or Moxfield list, name the deck, import it.
/// \details A deck that imports cleanly opens and the dialog closes; skipped lines are listed and the dialog stays open.
public sealed partial class ImportDeckViewModel : ObservableObject
{
    private readonly DeckImportService _importer;
    private readonly DeckSession _session;

    /// \brief Creates the dialog.
    /// \param importer Builds the deck from the text.
    /// \param session Opens (and saves) the imported deck.
    public ImportDeckViewModel(DeckImportService importer, DeckSession session)
    {
        ArgumentNullException.ThrowIfNull(importer);
        ArgumentNullException.ThrowIfNull(session);
        _importer = importer;
        _session = session;
    }

    /// \brief Raised when the import succeeded without problems: the dialog can close.
    public event EventHandler? Done;

    /// \brief Gets or sets the pasted deck list.
    [ObservableProperty]
    private string _text = string.Empty;

    /// \brief Gets or sets the deck name; blank names the deck after its Commanders.
    [ObservableProperty]
    private string _name = string.Empty;

    /// \brief Gets the outcome of the last import, or a hint.
    [ObservableProperty]
    private string? _summary;

    /// \brief Gets whether the import created (and opened) a deck; then Import is disabled, so it is not saved twice.
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ImportCommand))]
    private bool _deckCreated;

    /// \brief Gets whether the import is complete with nothing left to read.
    [ObservableProperty]
    private bool _isDone;

    /// \brief Gets the skipped lines ("Line 2: Unknown card: Bananas.").
    public ObservableCollection<string> Problems { get; } = [];

    private bool CanImport() => !DeckCreated;

    [RelayCommand(CanExecute = nameof(CanImport))]
    private async Task ImportAsync()
    {
        Problems.Clear();
        if (string.IsNullOrWhiteSpace(Text))
        {
            Summary = "Paste a deck list first.";
            return;
        }

        var result = await _importer.ImportAsync(Text);
        foreach (var problem in result.Problems)
        {
            Problems.Add(problem.LineNumber > 0 ? $"Line {problem.LineNumber}: {problem.Message}" : problem.Message);
        }

        if (result.Deck is not { } deck)
        {
            Summary = "No deck was created:";
            return;
        }

        var name = string.IsNullOrWhiteSpace(Name) ? CommanderTitle.Join(deck.Commanders.Select(commander => commander.Name)) : Name.Trim();
        await _session.ImportDeckAsync(name, deck);
        DeckCreated = true;
        var cards = deck.Entries.Sum(entry => entry.Quantity);
        Summary = Problems.Count == 0 ? $"Imported {cards} cards." : $"Imported {cards} cards. These lines were skipped:";
        if (Problems.Count == 0)
        {
            IsDone = true;
            Done?.Invoke(this, EventArgs.Empty);
        }
    }
}
