using System.Collections.ObjectModel;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The top search bar: real-time, debounced search of cards within the deck's color identity.
public sealed partial class CardSearchViewModel : ObservableObject
{
    /// \brief How long typing must pause before a search runs.
    public static readonly TimeSpan DebounceDelay = TimeSpan.FromMilliseconds(250);

    private readonly DeckSession _session;
    private readonly ICardSearchService _search;
    private readonly IPrintingService _printings;
    private readonly IDialogService _dialogs;
    private readonly TimeProvider _time;
    private CancellationTokenSource? _pending;
    private long _searchVersion;

    /// \brief Creates the search bar view model.
    /// \param session The open-deck session.
    /// \param search The card search service.
    /// \param printings The printing catalog, used to pick the printing of an added card.
    /// \param time The clock driving the debounce.
    public CardSearchViewModel(
        DeckSession session,
        ICardSearchService search,
        IPrintingService printings,
        IDialogService dialogs,
        TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(printings);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(time);
        _session = session;
        _search = search;
        _printings = printings;
        _dialogs = dialogs;
        _time = time;
    }

    /// \brief Gets or sets the text typed in the search bar; each change restarts the debounce.
    [ObservableProperty]
    private string _query = string.Empty;

    /// \brief Gets a short message about the last action (e.g. a card that could not be added).
    [ObservableProperty]
    private string? _statusMessage;

    /// \brief Gets the cards matching the last completed search.
    public ObservableCollection<CardSearchResult> Results { get; } = [];

    /// \brief Gets the search started by the latest query change (completed when idle); lets callers await it.
    public Task CurrentSearch { get; private set; } = Task.CompletedTask;

    partial void OnQueryChanged(string value)
    {
        _pending?.Cancel();
        _pending = new CancellationTokenSource();
        CurrentSearch = DebounceAndSearchAsync(value, ++_searchVersion, _pending.Token);
    }

    private async Task DebounceAndSearchAsync(string query, long version, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            Results.Clear();
            return;
        }

        try
        {
            await Task.Delay(DebounceDelay, _time, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        var results = await _search.SearchCardsAsync(query, _session.EffectiveColorIdentity);
        if (version != _searchVersion)
        {
            return;
        }

        Results.Clear();
        foreach (var result in results.Where(result => _session.Deck?.IsCommanderCard(result.OracleId, result.Name) != true))
        {
            Results.Add(result);
        }
    }

    [RelayCommand]
    private Task AddAsync(CardSearchResult? card) => AddCopiesAsync(card, 1);

    [RelayCommand]
    private Task AddMoreAsync(CardSearchResult? card)
    {
        if (card is null)
        {
            return Task.CompletedTask;
        }

        if (CopyCountPrompt.TryAsk(_dialogs, card.Name, out var count, out var error))
        {
            return AddCopiesAsync(card, count);
        }

        StatusMessage = error;
        return Task.CompletedTask;
    }

    private async Task AddCopiesAsync(CardSearchResult? card, int count)
    {
        if (card is null || _session.Deck is null)
        {
            return;
        }

        var printings = await _printings.GetPrintingsForCardAsync(Guid.Parse(card.OracleId));
        if (printings.Count == 0)
        {
            StatusMessage = $"{card.Name} has no known printing and cannot be added.";
            return;
        }

        var latest = printings[0]; // IPrintingService returns printings newest first.
        _session.AddToMainboard(card, latest, count);

        StatusMessage = null;
        Query = string.Empty; // closes the results list (an empty query clears the results).
    }
}
