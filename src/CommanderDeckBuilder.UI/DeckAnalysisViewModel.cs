using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The Analysis section: bracket, roles, gaps, tags and combos of the open deck. Its list has the cards that would
///        complete a combo.
public sealed partial class DeckAnalysisViewModel : DeckWideSuggestionsViewModel
{
    private readonly IScryLensService _scryLens;
    private readonly IBrowser _browser;

    /// \brief Creates the Analysis section.
    /// \param session The open-deck session.
    /// \param scryLens Analyzes the deck.
    /// \param printings The printing catalog, used to pick the printing of an added card.
    /// \param browser Opens the page of a combo.
    public DeckAnalysisViewModel(DeckSession session, IScryLensService scryLens, IPrintingService printings, IBrowser browser)
        : base(session, printings)
    {
        ArgumentNullException.ThrowIfNull(scryLens);
        ArgumentNullException.ThrowIfNull(browser);
        _scryLens = scryLens;
        _browser = browser;
    }

    /// <inheritdoc />
    public override string Name => "Analysis";

    /// <inheritdoc />
    public override string Title => "Bracket, roles, gaps and combos of the deck (ScryLens by Herz)";

    /// \brief Gets the analysis shown, or null.
    [ObservableProperty]
    private DeckAnalysis? _analysis;

    /// \brief Raised to search cards for the deck in the Suggested section.
    public event EventHandler<ScryLensSearch>? SearchRequested;

    /// <inheritdoc />
    protected override async Task<bool> AskAsync(Deck deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        DeckAnalysis? analysis = null;
        var request = ScryLensRequest.For(deck, Session.EffectiveColorIdentity);
        var shown = await SearchAsync(
            async () =>
            {
                analysis = await _scryLens.AnalyzeAsync(request);
                return analysis.Completers;
            },
            "ScryLens does not know this deck.",
            nothing: null);
        if (!IsSearching)
        {
            Analysis = shown ? analysis : null;
        }

        return shown;
    }

    /// <inheritdoc />
    protected override void Forget()
    {
        base.Forget();
        Analysis = null;
    }

    /// \brief Searches the cards that fill a gap.
    [RelayCommand]
    private void FindForGap(DeckGap? gap) => Request(gap?.Search);

    /// \brief Searches more cards with a tag of the deck.
    [RelayCommand]
    private void FindTag(ScryLensTag? tag) => Request(tag is null ? null : new ScryLensSearch { Tags = [tag.Slug] });

    private void Request(ScryLensSearch? search)
    {
        if (search is not null)
        {
            SearchRequested?.Invoke(this, search);
        }
    }

    /// \brief Opens the page of a combo, with its steps.
    [RelayCommand]
    private void OpenCombo(DeckCombo? combo)
    {
        if (combo?.Address is { } address)
        {
            _browser.Open(address);
        }
    }
}
