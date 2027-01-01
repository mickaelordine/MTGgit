using CommanderDeckBuilder.Core;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Data;

/// \brief Asks the local ScryLens engine and turns its answers into cards of the catalog.
public sealed class ScryLensService : IScryLensService, IDisposable
{
    /// \brief Asked besides the wanted cards, to fill the list once those that cannot be suggested are left out.
    private const int Spare = 240;

    /// \brief How many tags tell what a card does.
    private const int ShownTags = 4;

    /// \brief How many cards that complete a combo are listed.
    private const int ShownCompleters = 40;

    private readonly LocalStoragePaths _paths;
    private readonly Func<IScryLensEngine> _start;
    private readonly SemaphoreSlim _busy = new(1, 1);
    private IScryLensEngine? _engine;

    /// \brief Creates the service; the engine starts at the first question.
    /// \param paths The local storage paths.
    public ScryLensService(LocalStoragePaths paths)
        : this(paths, () => new WasmScryLensEngine(ScryLensAssets.Read()))
    {
    }

    /// \brief Creates the service with its own engine (tests).
    internal ScryLensService(LocalStoragePaths paths, Func<IScryLensEngine> start)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = paths;
        _start = start;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<SimilarCard>?> RecommendAsync(ScryLensRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        // Starting the engine and asking it must not run on the UI thread.
        return Task.Run(() => FindAsync(request, cancellationToken), cancellationToken);
    }

    /// <inheritdoc />
    public Task<DeckAnalysis> AnalyzeAsync(ScryLensRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        return Task.Run(async () =>
        {
            var deck = ScryLensQuery.DeckTextOf(request);
            var (report, combos) = await AskAsync(engine => (engine.Analyze(deck), engine.FindCombos(deck)), cancellationToken);
            return report.ToAnalysis(request.CommanderIdentity, combos.ToDeckCombos(), await CompletersAsync(combos, request, cancellationToken), combos.Date);
        }, cancellationToken);
    }

    /// \brief The catalog cards that would complete a combo of the deck.
    private async Task<IReadOnlyList<SimilarCard>> CompletersAsync(ScryLensCombos combos, ScryLensRequest request, CancellationToken cancellationToken)
    {
        var completers = combos.Completers().ToArray();
        await using var connection = new SqliteConnection(_paths.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        var cards = await PlayableCardsAsync(connection, completers.Select(card => card.Name), request, cancellationToken);
        return completers.Where(card => cards.ContainsKey(card.Name)).Take(ShownCompleters)
            .Select(card => new SimilarCard(cards[card.Name].ToResult(), 0, card.Combos)).ToArray();
    }

    /// \brief The catalog cards with the given names that the deck can play, by name.
    private static async Task<Dictionary<string, CardSearchCandidate>> PlayableCardsAsync(
        SqliteConnection connection, IEnumerable<string> names, ScryLensRequest request, CancellationToken cancellationToken) =>
        (await SqliteCardCandidates.ReadAsync(connection, "WHERE Name IN @names", new { names }, cancellationToken))
            .Where(card => CardSearchEligibility.IsEligible(card, request.CommanderIdentity, enforceColorIdentity: true, onlyCommanders: false))
            .GroupBy(card => card.Name, StringComparer.Ordinal)
            .ToDictionary(cards => cards.Key, cards => cards.First(), StringComparer.Ordinal);

    /// <inheritdoc />
    public Task<IReadOnlyList<ScryLensTag>> FindTagsAsync(string text, int limit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Task.Run(async () =>
        {
            var tags = await AskAsync(engine => engine.Tags(text), cancellationToken);
            return (IReadOnlyList<ScryLensTag>)tags
                .OrderByDescending(tag => tag.Slug.StartsWith(text, StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(tag => tag.Slug.Contains(text, StringComparison.OrdinalIgnoreCase))
                .Take(limit)
                .ToArray();
        }, cancellationToken);
    }

    /// \brief Stops the engine.
    public void Dispose() => _engine?.Dispose();

    private async Task<IReadOnlyList<SimilarCard>?> FindAsync(ScryLensRequest request, CancellationToken cancellationToken)
    {
        await using var connection = new SqliteConnection(_paths.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        CardSearchCandidate? similarTo = null;
        if (request.SimilarToOracleId is { } oracleId)
        {
            similarTo = (await SqliteCardCandidates.ReadAsync(connection, "WHERE OracleCards.OracleId = @oracleId", new { oracleId }, cancellationToken)).SingleOrDefault();
            if (similarTo is null)
            {
                return null;
            }
        }

        IReadOnlyList<ScryLensHit> hits;
        try
        {
            hits = await AskAsync(engine => engine.Discover(ScryLensQuery.For(request, request.Limit + Spare, similarTo)), cancellationToken);
        }
        catch (ScryLensException exception) when (similarTo is not null && exception.Message.StartsWith("Seed card not found", StringComparison.Ordinal))
        {
            return null;
        }

        var onlySimilar = similarTo is not null || request.Search.Like.Count > 0;
        var found = hits.Where(hit => !onlySimilar || hit.Groups?.Contains("like") == true).ToArray();
        var cards = await PlayableCardsAsync(connection, found.Select(hit => hit.Name), request, cancellationToken);
        var suggested = found.Where(hit => cards.TryGetValue(hit.Name, out var card) && !request.ExcludedOracleIds.Contains(card.OracleId)).Take(request.Limit).ToArray();
        var best = suggested.Max(hit => hit.Score) is > 0 and var top ? top : 1;
        return suggested
            .Select(hit => new SimilarCard(cards[hit.Name].ToResult(), (hit.Score ?? 0) / best, hit.Tags.Take(ShownTags).Select(OracleTagIndex.EffectNameOf).ToArray())
            {
                Facts = new ScryLensFacts(new CardPrice(hit.PriceEur, hit.PriceUsd), hit.GameChanger, hit.IsSleeper, hit.IsNewRelease, hit.ComboWith ?? []),
            })
            .ToArray();
    }

    /// \brief Asks the engine, one question at a time; the first one starts it.
    private async Task<T> AskAsync<T>(Func<IScryLensEngine, T> ask, CancellationToken cancellationToken)
    {
        await _busy.WaitAsync(cancellationToken);
        try
        {
            _engine ??= _start();
            return ask(_engine);
        }
        catch (Exception exception) when (exception is not ScryLensException)
        {
            // A crashed engine cannot be asked again: the next question starts a new one.
            _engine?.Dispose();
            _engine = null;
            throw;
        }
        finally
        {
            _busy.Release();
        }
    }
}
