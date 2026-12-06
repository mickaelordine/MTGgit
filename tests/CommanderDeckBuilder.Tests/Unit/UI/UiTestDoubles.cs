using CommanderDeckBuilder.Data;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

internal sealed record SearchCall(string Query, ColorIdentity Identity, bool EnforceColorIdentity, bool OnlyCommanders);

/// \brief Card search fake: records every call and answers from an in-memory catalog by substring.
internal sealed class FakeCardSearchService : ICardSearchService
{
    public List<CardSearchResult> Catalog { get; } = [];

    public List<SearchCall> Calls { get; } = [];

    /// \brief Optional gate awaited before answering a query, to let tests reorder responses.
    public Func<string, Task>? Gate { get; set; }

    public async Task<IReadOnlyList<CardSearchResult>> SearchCardsAsync(
        string query,
        ColorIdentity commanderIdentity,
        bool enforceColorIdentity = true,
        bool onlyCommanders = false,
        int limit = 50)
    {
        Calls.Add(new SearchCall(query, commanderIdentity, enforceColorIdentity, onlyCommanders));
        if (Gate is not null)
        {
            await Gate(query);
        }

        return Catalog
            .Where(card => card.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
            .Where(card => !onlyCommanders || card.IsPossibleCommander)
            .Where(card => !enforceColorIdentity || ColorIdentity.Parse(card.ColorIdentity).IsSubsetOf(commanderIdentity))
            .Take(limit)
            .ToArray();
    }
}

/// \brief Printing catalog fake: printings per oracle id, newest first like the real service.
internal sealed class FakePrintingService : IPrintingService
{
    public Dictionary<Guid, List<CardPrinting>> Printings { get; } = [];

    public CardPrinting Add(CardSearchResult card, string setCode, string collectorNumber, DateOnly releasedAt)
    {
        var printing = new CardPrinting(
            Cards.GuidFor($"{card.Name}|{setCode}|{collectorNumber}"),
            setCode,
            setCode + " set",
            collectorNumber,
            releasedAt,
            $"https://cards.test/{setCode}/{collectorNumber}.jpg",
            null);
        var oracleId = Guid.Parse(card.OracleId);
        if (!Printings.TryGetValue(oracleId, out var list))
        {
            Printings[oracleId] = list = [];
        }

        list.Add(printing);
        list.Sort((left, right) => Nullable.Compare(right.ReleasedAt, left.ReleasedAt));
        return printing;
    }

    /// \brief Optional gate awaited before answering, to let tests reorder responses.
    public Func<Guid, Task>? Gate { get; set; }

    public async Task<IReadOnlyList<CardPrinting>> GetPrintingsForCardAsync(Guid oracleId)
    {
        if (Gate is not null)
        {
            await Gate(oracleId);
        }

        return Printings.TryGetValue(oracleId, out var list) ? list.ToArray() : [];
    }

    public Task<bool> IsPrintingForCardAsync(Guid oracleId, Guid scryfallId) =>
        Task.FromResult(Printings.TryGetValue(oracleId, out var list) && list.Any(printing => printing.ScryfallId == scryfallId));
}

/// \brief Theme fake that remembers every applied identity.
internal sealed class RecordingThemeService : IColorIdentityThemeService
{
    public List<ColorIdentity> Applied { get; } = [];

    public ColorIdentity CurrentIdentity => Applied.Count == 0 ? default : Applied[^1];

    public void Apply(ColorIdentity identity) => Applied.Add(identity);
}

/// \brief Image cache fake that maps each printing to a deterministic local path.
internal sealed class FakeImageCacheService : IImageCacheService
{
    public List<Guid> Requests { get; } = [];

    public bool Fails { get; set; }

    public Task<string> GetImagePathAsync(Guid scryfallId, Uri imageUri, CancellationToken cancellationToken = default)
    {
        Requests.Add(scryfallId);
        return Fails
            ? Task.FromException<string>(new System.Net.Http.HttpRequestException("offline"))
            : Task.FromResult(PathFor(scryfallId));
    }

    public static string PathFor(Guid scryfallId) => $"cache-{scryfallId:N}.jpg";
}

/// \brief Well-known cards used by the UI tests.
internal static class Cards
{
    public static CardSearchResult Commander(string name, string identity, string typeLine = "Legendary Creature", string? oracleText = null) =>
        new(OracleIdFor(name), name, name.ToLowerInvariant(), identity, true, typeLine, oracleText);

    public static CardSearchResult Card(string name, string identity, string typeLine = "Artifact") =>
        new(OracleIdFor(name), name, name.ToLowerInvariant(), identity, false, typeLine, null);

    public static string OracleIdFor(string name) => GuidFor("oracle:" + name).ToString("D");

    public static Guid GuidFor(string value)
    {
        var bytes = System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes(value));
        return new Guid(bytes);
    }

    public static readonly CardSearchResult Atraxa = Commander("Atraxa, Praetors' Voice", "B,G,U,W");
    public static readonly CardSearchResult Brago = Commander("Brago, King Eternal", "U,W");
    public static readonly CardSearchResult Korvold = Commander("Korvold, Fae-Cursed King", "B,G,R");
    public static readonly CardSearchResult Krenko = Commander("Krenko, Mob Boss", "R", oracleText:
        "{T}: Create X 1/1 red Goblin creature tokens, where X is the number of Goblins you control.");

    public static readonly CardSearchResult Tymna = Commander("Tymna the Weaver", "B,W",
        "Legendary Creature",
        "Lifelink\nAt the beginning of your postcombat main phase, you may pay X life, where X is the number of opponents that were dealt combat damage this turn. If you do, draw X cards.\nPartner (You can have two commanders if both have partner.)");

    public static readonly CardSearchResult Kraum = Commander("Kraum, Ludevic's Opus", "R,U",
        "Legendary Creature",
        "Flying, haste\nWhenever an opponent casts their second spell each turn, draw a card.\nPartner (You can have two commanders if both have partner.)");

    public static readonly CardSearchResult Pir = Commander("Pir, Imaginative Rascal", "G",
        "Legendary Creature",
        "Partner with Toothy, Imaginary Friend (When this creature enters, target player may put Toothy into their hand from their library, then shuffle.)\nIf one or more counters would be put on a permanent your team controls, that many plus one of each of those kinds of counters are put on that permanent instead.");

    public static readonly CardSearchResult Toothy = Commander("Toothy, Imaginary Friend", "U",
        "Legendary Creature",
        "Partner with Pir, Imaginative Rascal (When this creature enters, target player may put Pir into their hand from their library, then shuffle.)\nWhenever you draw a card, put a +1/+1 counter on Toothy.");

    public static readonly CardSearchResult Wilson = Commander("Wilson, Refined Grizzly", "G",
        "Legendary Creature — Bear Warrior",
        "Ward {2}\nChoose a Background (You can have a Background as a second commander.)");

    public static readonly CardSearchResult RaisedByGiants = Commander("Raised by Giants", "G",
        "Legendary Enchantment — Background",
        "Commander creatures you own have base power and toughness 10/10 and are Giants in addition to their other types.");

    public static readonly CardSearchResult FourteenthDoctor = Commander("The Fourteenth Doctor", "R,W",
        "Legendary Creature — Time Lord Doctor",
        "Whenever you cast your first spell each turn, reveal the top card of your library.");

    public static readonly CardSearchResult DonnaNoble = Commander("Donna Noble", "W",
        "Legendary Creature",
        "Whenever Donna Noble or another creature you control is dealt damage, target creature deals that much damage to target opponent.\nDoctor's companion (You can have two commanders if the other is the Doctor.)");

    public static readonly CardSearchResult Thrasios = Commander("Thrasios, Triton Hero", "G,U",
        "Legendary Creature — Merfolk Wizard",
        "{4}: Scry 1.\nPartner (You can have two commanders if both have partner.)");
}

/// \brief Dialog fake: the test decides what the user does in the modal and whether it is confirmed.
internal sealed class FakeDialogService : IDialogService
{
    public Func<PrintingSelectorViewModel, bool> OnPrintingSelector { get; set; } = _ => false;

    public bool ShowPrintingSelector(PrintingSelectorViewModel selector) => OnPrintingSelector(selector);
}

/// \brief Builds the main view model over fakes so tests only state what they care about.
internal sealed class UiHarness
{
    public FakeCardSearchService Search { get; } = new();

    public RecordingThemeService Theme { get; } = new();

    public FakeImageCacheService ImageCache { get; } = new();

    public FakePrintingService Printings { get; } = new();

    public Microsoft.Extensions.Time.Testing.FakeTimeProvider Time { get; } = new();

    public DeckSession Session { get; }

    public UiHarness()
    {
        Session = new DeckSession(Theme);
    }

    public FakeDialogService Dialogs { get; } = new();

    public MainWindowViewModel CreateMainViewModel() =>
        new(Session, Search, new CardPreviewViewModel(ImageCache, Printings), CreateCardSearch(), CreateZones(),
            new TagEditorViewModel(Session, new TagSuggestionService()), new SettingsViewModel(new NoBaseTheme()), new CatalogSyncViewModel(new IdleSync()));

    public DeckZonesViewModel CreateZones() =>
        new(Session, Dialogs, () => new PrintingSelectorViewModel(Printings, ImageCache));

    public CardSearchViewModel CreateCardSearch() => new(Session, Search, Printings, Time);

    public static async Task<MainWindowViewModel> WithCommanderAsync(UiHarness harness, CardSearchResult commander)
    {
        harness.Search.Catalog.Add(commander);
        var viewModel = harness.CreateMainViewModel();
        viewModel.PrimaryCommander.Query = commander.Name;
        await viewModel.PrimaryCommander.SearchCommand.ExecuteAsync(null);
        viewModel.PrimaryCommander.SelectCommand.Execute(viewModel.PrimaryCommander.Results.Single());
        return viewModel;
    }
}

/// \brief Base theme stub for view-model tests that do not look at the base theme.
internal sealed class NoBaseTheme : IBaseThemeService
{
    public BaseTheme Current { get; private set; }

    public void Apply(BaseTheme theme) => Current = theme;
}

/// \brief Catalog sync stub for view models that do not start the sync.
internal sealed class IdleSync : IScryfallSyncService
{
    public Task<SyncResult> SynchronizeAsync(IProgress<SyncProgress>? progress = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(new SyncResult(Downloaded: false));
}
