using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.UI;

/// \brief Search-as-you-type: runs a search after a short pause in typing and shows only the newest answer.
/// \details Shared by the card search bar and the Commander slots of the new-deck dialog.
public sealed class DebouncedSearch
{
    /// \brief The typing pause before a search starts.
    public static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(250);

    private readonly TimeProvider _time;
    private readonly Func<string, Task<IReadOnlyList<CardSearchResult>>> _search;
    private readonly Action<IReadOnlyList<CardSearchResult>> _show;
    private CancellationTokenSource? _pending;
    private long _version;

    /// \brief Creates the debounced search.
    /// \param time The clock driving the pause.
    /// \param search Runs the search for a query.
    /// \param show Shows the results (an empty list for a blank query).
    public DebouncedSearch(
        TimeProvider time,
        Func<string, Task<IReadOnlyList<CardSearchResult>>> search,
        Action<IReadOnlyList<CardSearchResult>> show)
    {
        ArgumentNullException.ThrowIfNull(time);
        ArgumentNullException.ThrowIfNull(search);
        ArgumentNullException.ThrowIfNull(show);
        _time = time;
        _search = search;
        _show = show;
    }

    /// \brief Gets the search started by the last submitted query (completed when idle).
    public Task Current { get; private set; } = Task.CompletedTask;

    /// \brief Submits the text now in the search box; any earlier pending search is dropped.
    /// \param query The typed text.
    public void Submit(string query)
    {
        Invalidate();
        _pending = new CancellationTokenSource();
        Current = RunAsync(query, _version, _pending.Token);
    }

    /// \brief Drops the pending search and any answer still on its way.
    public void Invalidate()
    {
        _pending?.Cancel();
        _version++;
        Current = Task.CompletedTask;
    }

    private async Task RunAsync(string query, long version, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            _show([]);
            return;
        }

        try
        {
            await Task.Delay(Delay, _time, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        var results = await _search(query);
        if (version == _version)
        {
            _show(results);
        }
    }
}
