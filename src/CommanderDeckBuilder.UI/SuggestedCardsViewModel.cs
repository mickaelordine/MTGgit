using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.RegularExpressions;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief A choice of a filter.
/// \param Value The value; empty for no filter.
/// \param Label The text shown.
public sealed record FilterChoice(string Value, string Label);

/// \brief An order of the found cards.
/// \param Order The order.
/// \param Label The text shown.
public sealed record ScryLensOrderChoice(ScryLensOrder Order, string Label);

/// \brief The Suggested section: the cards ScryLens's model would add to the open deck, and its search.
/// \details The search is the text: the filter controls read it and edit it.
public sealed partial class SuggestedCardsViewModel : DeckWideSuggestionsViewModel
{
    private const int PageSize = 60;
    private const int ShownTags = 12;

    private readonly IScryLensService _scryLens;
    private int _limit = PageSize;
    private long _tagVersion;

    /// \brief Creates the Suggested section.
    /// \param session The open-deck session.
    /// \param scryLens The ScryLens model.
    /// \param printings The printing catalog, used to pick the printing of an added card.
    public SuggestedCardsViewModel(DeckSession session, IScryLensService scryLens, IPrintingService printings)
        : base(session, printings)
    {
        ArgumentNullException.ThrowIfNull(scryLens);
        _scryLens = scryLens;
    }

    /// <inheritdoc />
    public override string Name => "Suggested";

    /// <inheritdoc />
    public override string Title => "Cards that would fit this deck, and the ScryLens search (ScryLens by Herz)";

    /// \brief Gets the card types of the type filter.
    public static IReadOnlyList<FilterChoice> Types { get; } =
    [
        new("", "Any type"), new("creature", "Creatures"), new("instant", "Instants"), new("sorcery", "Sorceries"), new("artifact", "Artifacts"),
        new("enchantment", "Enchantments"), new("planeswalker", "Planeswalkers"), new("land", "Lands"), new("permanent", "Nonland permanents"),
        new("noncreature", "Noncreature"),
    ];

    /// \brief Gets the limits of the mana value filter.
    public static IReadOnlyList<FilterChoice> ManaValues { get; } = [new("", "Any MV"), .. Enumerable.Range(0, 9).Select(value => new FilterChoice($"{value}", $"MV ≤ {value}"))];

    /// \brief Gets the limits of the price filter.
    public static IReadOnlyList<FilterChoice> Prices { get; } = [new("", "Any price"), .. new[] { "0.5", "1", "2", "5", "10", "20", "50" }.Select(value => new FilterChoice(value, $"≤ €{value}"))];

    /// \brief Gets the orders.
    public static IReadOnlyList<ScryLensOrderChoice> Orders { get; } =
    [
        new(ScryLensOrder.BestMatch, "Best match"), new(ScryLensOrder.RareGems, "Rare gems"), new(ScryLensOrder.Newest, "Newest"),
        new(ScryLensOrder.ManaValue, "Mana value"), new(ScryLensOrder.PriceEur, "Cheapest (€)"), new(ScryLensOrder.PriceUsd, "Cheapest ($)"),
        new(ScryLensOrder.MostSignals, "Most reasons"),
    ];

    /// \brief Gets or sets the search, in the syntax of ScryLensSearchText; empty for the best cards for the deck.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TypeFilter), nameof(ManaValueFilter), nameof(PriceFilter), nameof(Order), nameof(NoGameChangers),
        nameof(NoTwoCardCombos), nameof(NewOnly), nameof(IncludesLands), nameof(UsesDeck))]
    private string _searchText = string.Empty;

    /// \brief Gets whether the list may go on.
    [ObservableProperty]
    private bool _canShowMore;

    /// \brief Gets the tags that match the words being typed.
    public ObservableCollection<ScryLensTag> TagMatches { get; } = [];

    /// \brief Gets the latest look-up of the tags (completed when idle).
    public Task TagUpdate { get; private set; } = Task.CompletedTask;

    private ScryLensSearch Search => ScryLensSearchText.Parse(SearchText);

    /// \brief Gets or sets the type asked; null (a type that is not among the choices) is ignored.
    public string? TypeFilter
    {
        get => Search.Type ?? string.Empty;
        set => Choose(TypeFilter, value, search => search with { Type = NullIfEmpty(value) });
    }

    /// \brief Gets or sets the highest mana value.
    public string? ManaValueFilter
    {
        get => TextOf(Search.ManaValueMax);
        set => Choose(ManaValueFilter, value, search => search with { ManaValueMax = NumberOf(value) });
    }

    /// \brief Gets or sets the highest price in euros.
    public string? PriceFilter
    {
        get => TextOf(Search.EurMax);
        set => Choose(PriceFilter, value, search => search with { EurMax = NumberOf(value) });
    }

    /// \brief Gets or sets the order.
    public ScryLensOrder Order
    {
        get => Search.Order;
        set => Choose(Order, value, search => search with { Order = value });
    }

    /// \brief Gets or sets whether Game Changers are left out.
    public bool NoGameChangers
    {
        get => Search.NoGameChangers;
        set => Choose(NoGameChangers, value, search => search with { NoGameChangers = value });
    }

    /// \brief Gets or sets whether cards that make a two-card combo with the deck are left out.
    public bool NoTwoCardCombos
    {
        get => Search.NoTwoCardCombos;
        set => Choose(NoTwoCardCombos, value, search => search with { NoTwoCardCombos = value });
    }

    /// \brief Gets or sets whether only cards never printed before are shown.
    public bool NewOnly
    {
        get => Search.NewOnly;
        set => Choose(NewOnly, value, search => search with { NewOnly = value });
    }

    /// \brief Gets or sets whether lands are shown too.
    public bool IncludesLands
    {
        get => Search.IncludesLands;
        set => Choose(IncludesLands, value, search => search with { IncludesLands = value });
    }

    /// \brief Gets or sets whether the cards that fit the deck best come first.
    public bool UsesDeck
    {
        get => Search.UsesDeck;
        set => Choose(UsesDeck, value, search => search with { UsesDeck = value });
    }

    /// \brief Replaces the search and runs it at the next visit of the section.
    /// \param search What to look for.
    public void Prepare(ScryLensSearch search) => SearchText = ScryLensSearchText.Format(search);

    /// <inheritdoc />
    protected override void BeforeRefresh() => _limit = PageSize;

    /// <inheritdoc />
    protected override async Task<bool> AskAsync(Deck deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        var search = Search;
        var limit = _limit;
        var found = 0;
        var request = ScryLensRequest.For(deck, Session.EffectiveColorIdentity) with { Search = search, Limit = limit };
        var shown = await SearchAsync(
            async () =>
            {
                var cards = await _scryLens.RecommendAsync(request);
                found = cards?.Count ?? 0;
                return cards;
            },
            "ScryLens does not know this deck.",
            string.IsNullOrWhiteSpace(SearchText) ? "ScryLens found no card for this deck." : "No card matches this search.");
        if (!IsSearching)
        {
            CanShowMore = shown && found >= limit;
            StatusMessage ??= search.Unknown.Count > 0 ? "Not understood, so ignored: " + string.Join(", ", search.Unknown) : null;
        }

        return shown;
    }

    /// <inheritdoc />
    protected override string KeyOf(Deck deck) => base.KeyOf(deck) + "\n" + SearchText;

    /// <inheritdoc />
    protected override void Forget()
    {
        base.Forget();
        SearchText = string.Empty;
        CanShowMore = false;
    }

    /// \brief Makes the list longer.
    [RelayCommand]
    private Task ShowMoreAsync()
    {
        _limit += PageSize;
        return AskAgainAsync();
    }

    /// \brief Empties the search: the best cards for the deck again.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ClearSearchAsync()
    {
        SearchText = string.Empty;
        return Update = RefreshCommand.ExecuteAsync(null);
    }

    /// \brief Puts a tag in the search, in the place of the words it was found with.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task PickTagAsync(ScryLensTag? tag)
    {
        if (tag is null || TypedTag(SearchText) is not { } typed)
        {
            return Task.CompletedTask;
        }

        SearchText = $"{SearchText[..typed.Start]}{(typed.Excluded ? "-" : string.Empty)}otag:{tag.Slug}";
        HideTags();
        return Update = RefreshCommand.ExecuteAsync(null);
    }

    partial void OnSearchTextChanged(string value) => TagUpdate = OfferTagsAsync(value);

    /// \brief Offers the tags of the words being typed; an older look-up still running is ignored.
    private async Task OfferTagsAsync(string text)
    {
        var version = ++_tagVersion;
        IReadOnlyList<ScryLensTag> tags = [];
        if (TypedTag(text) is { } typed)
        {
            try
            {
                tags = await _scryLens.FindTagsAsync(typed.Text, ShownTags);
            }
            catch (Exception)
            {
                // Only a help while typing: the search itself tells what is wrong.
            }
        }

        if (version == _tagVersion)
        {
            TagMatches.Clear();
            foreach (var tag in tags)
            {
                TagMatches.Add(tag);
            }
        }
    }

    private void HideTags()
    {
        _tagVersion++;
        TagMatches.Clear();
    }

    /// \brief The tag being typed at the end of the text: after "otag:", or the last plain words ("draw eng" is "draw-eng").
    private static (int Start, bool Excluded, string Text)? TypedTag(string text)
    {
        var match = TypedTagPattern().Match(text);
        if (!match.Success)
        {
            return null;
        }

        var words = match.Groups["words"];
        return words.Success
            ? (words.Index, false, Regex.Replace(words.Value, @"\s+", "-").ToLowerInvariant())
            : (match.Groups["tag"].Index, match.Groups["not"].Length > 0, match.Groups["slug"].Value.ToLowerInvariant());
    }

    [GeneratedRegex(@"(?:^|\s)(?:(?<tag>(?<not>-?)(?:otag|tag|oracletag|function):(?<slug>[\w-]+))|(?<words>(?=.{3})[a-z][a-z0-9-]*(?:\s+[a-z][a-z0-9-]*){0,3}))$", RegexOptions.IgnoreCase)]
    private static partial Regex TypedTagPattern();

    /// \brief A control was used: edits the text and searches, unless the value is the one shown already.
    private void Choose<T>(T shown, T chosen, Func<ScryLensSearch, ScryLensSearch> edit)
    {
        if (chosen is null || EqualityComparer<T>.Default.Equals(shown, chosen))
        {
            return;
        }

        SearchText = ScryLensSearchText.Format(edit(Search));
        HideTags();
        Update = RefreshCommand.ExecuteAsync(null);
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;

    private static decimal? NumberOf(string? value) => string.IsNullOrEmpty(value) ? null : decimal.Parse(value, CultureInfo.InvariantCulture);

    private static string TextOf(decimal? value) => value?.ToString("0.##", CultureInfo.InvariantCulture) ?? string.Empty;
}
