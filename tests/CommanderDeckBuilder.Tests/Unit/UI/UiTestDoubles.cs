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

    public CardPrinting Add(CardSearchResult card, string setCode, string collectorNumber, DateOnly releasedAt, CardPrice price = default, bool doubleFaced = false)
    {
        var printing = new CardPrinting(
            Cards.GuidFor($"{card.Name}|{setCode}|{collectorNumber}"),
            setCode,
            setCode + " set",
            collectorNumber,
            releasedAt,
            $"https://cards.test/{setCode}/{collectorNumber}.jpg",
            null,
            price,
            doubleFaced ? $"https://cards.test/{setCode}/{collectorNumber}-back.jpg" : null);
        var oracleId = Guid.Parse(card.OracleId);
        if (!Printings.TryGetValue(oracleId, out var list))
        {
            Printings[oracleId] = list = [];
        }

        list.Add(printing);
        list.Sort((left, right) => Nullable.Compare(right.ReleasedAt, left.ReleasedAt));
        return printing;
    }

    public Exception? PricesFailure { get; set; }

    public Task<IReadOnlyDictionary<Guid, CardPrice>> GetPricesAsync(IEnumerable<Guid> scryfallIds)
    {
        if (PricesFailure is not null)
        {
            return Task.FromException<IReadOnlyDictionary<Guid, CardPrice>>(PricesFailure);
        }

        var wanted = scryfallIds.ToHashSet();
        IReadOnlyDictionary<Guid, CardPrice> prices = Printings.Values.SelectMany(list => list)
            .Where(printing => wanted.Contains(printing.ScryfallId))
            .ToDictionary(printing => printing.ScryfallId, printing => printing.Price);
        return Task.FromResult(prices);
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

    public Task<string> GetBackImagePathAsync(Guid scryfallId, Uri imageUri, CancellationToken cancellationToken = default)
    {
        Requests.Add(scryfallId);
        return Fails
            ? Task.FromException<string>(new System.Net.Http.HttpRequestException("offline"))
            : Task.FromResult(BackPathFor(scryfallId));
    }

    public static string PathFor(Guid scryfallId) => $"cache-{scryfallId:N}.jpg";

    public static string BackPathFor(Guid scryfallId) => $"cache-{scryfallId:N}-back.jpg";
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

    public Func<NewDeckViewModel, bool> OnNewDeck { get; set; } = _ => false;

    public bool ShowNewDeck(NewDeckViewModel dialog) => OnNewDeck(dialog);

    public Func<string, string, string?> OnAskText { get; set; } = (_, _) => null;

    public string? AskText(string title, string initialText) => OnAskText(title, initialText);

    public Func<string, IReadOnlyList<FolderChoice>, FolderChoice?> OnChooseFolder { get; set; } = (_, _) => null;

    public FolderChoice? ChooseFolder(string title, IReadOnlyList<FolderChoice> choices) => OnChooseFolder(title, choices);

    public Action<ImportDeckViewModel> OnImportDeck { get; set; } = _ => { };

    public void ShowImportDeck(ImportDeckViewModel dialog) => OnImportDeck(dialog);

    public Action<BulkEditViewModel> OnBulkEdit { get; set; } = _ => { };

    public void ShowBulkEdit(BulkEditViewModel dialog) => OnBulkEdit(dialog);

    public Action<ExportDeckViewModel> OnExportDeck { get; set; } = _ => { };

    public void ShowExportDeck(ExportDeckViewModel dialog) => OnExportDeck(dialog);

    public Action<HistoryViewModel> OnHistory { get; set; } = _ => { };

    public void ShowHistory(HistoryViewModel history) => OnHistory(history);

    public Func<string, string, bool> OnConfirm { get; set; } = (_, _) => false;

    public bool Confirm(string title, string message) => OnConfirm(title, message);

    public Action<BranchesViewModel> OnBranches { get; set; } = _ => { };

    public void ShowBranches(BranchesViewModel branches) => OnBranches(branches);

    public Func<MergeViewModel, bool> OnMerge { get; set; } = _ => false;

    public bool ShowMerge(MergeViewModel merge) => OnMerge(merge);

    public Action<LibraryBackupViewModel> OnBackup { get; set; } = _ => { };

    public void ShowBackup(LibraryBackupViewModel backup) => OnBackup(backup);

    /// \brief The file or folder the user picks, or null to cancel.
    public string? PickedPath { get; set; }

    public string? SuggestedName { get; private set; }

    public string? AskSaveBackup(string suggestedName)
    {
        SuggestedName = suggestedName;
        return PickedPath;
    }

    public string? AskOpenBackup() => PickedPath;

    public string? AskDirectory(string title, string? current) => PickedPath;
}

/// \brief Browser fake: remembers the opened addresses.
internal sealed class FakeBrowser : IBrowser
{
    public List<Uri> Opened { get; } = [];

    public void Open(Uri address) => Opened.Add(address);
}

/// \brief Clipboard fake: remembers the copied text.
internal sealed class FakeClipboard : IClipboard
{
    public string? Text { get; private set; }

    public bool Fails { get; set; }

    public void SetText(string text)
    {
        if (Fails)
        {
            throw new System.Runtime.InteropServices.COMException("OpenClipboard failed", unchecked((int)0x800401D0));
        }

        Text = text;
    }
}

/// \brief Builds the main view model over fakes so tests only state what they care about.
internal sealed class UiHarness
{
    public FakeCardSearchService Search { get; } = new();

    public RecordingThemeService Theme { get; } = new();

    public FakeImageCacheService ImageCache { get; } = new();

    public FakePrintingService Printings { get; } = new();

    public Microsoft.Extensions.Time.Testing.FakeTimeProvider Time { get; } = new();

    public FakeDeckRepository Decks { get; } = new();

    public FakeTagUsageStore TagUsages { get; } = new();

    public InMemoryTagColorStore TagColors { get; } = new();

    public FakeDeckCardCatalog Catalog { get; } = new();

    public FakeClipboard Clipboard { get; } = new();

    public DeckSession Session { get; }

    public InMemoryDeckHistoryStore History { get; } = new();

    public DeckVersionControlService VersionControl { get; }

    public UiHarness()
    {
        VersionControl = new DeckVersionControlService(History, new DeckDiffService(), Time);
        Session = new DeckSession(Theme, Decks, Printings, VersionControl, new DeckBranchService(History, new DeckDiffService(), Time));
    }

    public FakeDialogService Dialogs { get; } = new();

    public MainWindowViewModel CreateMainViewModel() =>
        new(Session, new CardPreviewViewModel(ImageCache, Printings), CreateCardSearch(), CreateZones(),
            new TagEditorViewModel(Session, new TagSuggestionService(), TagUsages, Decks, Time), Dialogs, CreateExportDeck, CreateHistory, CreateBulkEdit, Printings,
            new DeckLinksViewModel(Session, new DeckExportService(Printings), Clipboard, Browser), new DeckInfoViewModel(Session, ManaCosts),
            new SimilarCardsViewModel(Session, Similarity, Printings), new ScryLensCardsViewModel(Session, ScryLens, Printings), new SuggestedCardsViewModel(Session, ScryLens, Printings), new DeckAnalysisViewModel(Session, ScryLens, Printings, Browser),
            CreateBranches, Legality);

    public FakeLegalitySource Legality { get; } = new();

    public BranchesViewModel CreateBranches() => new(Session, Dialogs);

    public FakeLibraryBackup Backup { get; } = new();

    public LibraryBackupViewModel CreateBackup() => new(Backup, Dialogs, new TagColorBook(TagColors), Time);

    public FakeScryLensService ScryLens { get; } = new();

    public FakeSimilarityService Similarity { get; } = new();

    public FakeManaCostSource ManaCosts { get; } = new();

    public FakeBrowser Browser { get; } = new();

    public FakeHiddenGemSource HiddenGemSource { get; } = new();

    public HiddenGemsViewModel CreateHiddenGems() => new(HiddenGemSource, Catalog, ImageCache);

    public FakeSeedSource Seeds { get; } = new();

    public FakeDeckTokenCatalog Tokens { get; } = new();

    public PlaytestViewModel CreatePlaytest() => new(Seeds, Printings, ImageCache, Tokens);

    public BulkEditViewModel CreateBulkEdit() => new(new DeckImportService(Catalog), Session);

    public ShellViewModel CreateShell(bool start = true)
    {
        var shell = new ShellViewModel(new HomeViewModel(Decks, Session, Dialogs, CreateNewDeck, () => ImportDeckDialog ?? CreateImportDeck(), CreateBackup()), CreateMainViewModel(), Session,
            new SettingsViewModel(new NoBaseTheme()), new CatalogSyncViewModel(new IdleSync()), CreatePlaytest(),
            new AppUpdateViewModel(new FakeAppUpdateService()), CreateHiddenGems(),
            new WhatsNewViewModel(new FakeReleaseNotesSource([]), new FakeWhatsNewStore(), new FakeAppUpdateService()));
        if (start)
        {
            shell.Start();
        }

        return shell;
    }

    public DeckZonesViewModel CreateZones() =>
        new(Session, Dialogs, () => new PrintingSelectorViewModel(Printings, ImageCache), new TagColorBook(TagColors), Clipboard, Printings);

    public CardSearchViewModel CreateCardSearch() => new(Session, Search, Printings, Dialogs, Time);

    public NewDeckViewModel CreateNewDeck() => new(Search, Time);

    /// \brief The import dialog the Home will show, when a test prepared it.
    public ImportDeckViewModel? ImportDeckDialog { get; set; }

    public ImportDeckViewModel CreateImportDeck() => new(new DeckImportService(Catalog), Session);

    public HistoryViewModel CreateHistory() => new(Session, Printings, ImageCache, Dialogs);

    public ExportDeckViewModel CreateExportDeck() => new(new DeckExportService(Printings), Session, Clipboard);

    /// \brief Opens the builder on a new deck led by the Commander, named after it.
    public static async Task<MainWindowViewModel> WithCommanderAsync(UiHarness harness, CardSearchResult commander)
    {
        var viewModel = harness.CreateMainViewModel();
        await harness.Session.CreateDeckAsync(commander.Name, commander, null);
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

internal sealed record SavedSnapshot(Guid Id, string Name, IReadOnlyList<string> Entries, Deck Deck);

/// \brief Deck repository fake: keeps a snapshot of every save in memory.
internal sealed class FakeDeckRepository : IDeckRepository
{
    public Dictionary<Guid, SavedSnapshot> Saved { get; } = [];

    public bool Fails { get; set; }

    public bool ListFails { get; set; }

    public bool LoadFails { get; set; }

    public FavoriteRanking Favorites { get; private set; } = FavoriteRanking.Empty;

    public Dictionary<Guid, DeckFolder> Folders { get; } = [];

    public Dictionary<Guid, Guid?> DeckFolders { get; } = [];

    public Task<IReadOnlyList<DeckFolder>> ListFoldersAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<DeckFolder>>(Folders.Values.ToArray());

    public Task SaveFolderAsync(DeckFolder folder, CancellationToken cancellationToken = default)
    {
        if (Fails)
        {
            return Task.FromException(new System.IO.IOException("disk full"));
        }

        Folders[folder.Id] = folder;
        return Task.CompletedTask;
    }

    public Task DeleteFolderAsync(Guid folderId, CancellationToken cancellationToken = default)
    {
        var parentId = Folders[folderId].ParentId;
        foreach (var child in Folders.Values.Where(folder => folder.ParentId == folderId).ToArray())
        {
            Folders[child.Id] = child with { ParentId = parentId };
        }

        foreach (var deck in DeckFolders.Where(pair => pair.Value == folderId).Select(pair => pair.Key).ToArray())
        {
            DeckFolders[deck] = parentId;
        }

        Folders.Remove(folderId);
        return Task.CompletedTask;
    }

    public Task MoveDeckAsync(Guid deckId, Guid? folderId, CancellationToken cancellationToken = default)
    {
        DeckFolders[deckId] = folderId;
        return Task.CompletedTask;
    }

    public Task DeleteDeckAsync(Guid deckId, CancellationToken cancellationToken = default)
    {
        Saved.Remove(deckId);
        DeckFolders.Remove(deckId);
        return Task.CompletedTask;
    }

    public Task SaveFavoritesAsync(FavoriteRanking ranking, CancellationToken cancellationToken = default)
    {
        if (Fails)
        {
            return Task.FromException(new System.IO.IOException("disk full"));
        }

        Favorites = ranking;
        return Task.CompletedTask;
    }

    public Task SaveAsync(Guid id, string name, Deck deck, CancellationToken cancellationToken = default)
    {
        if (Fails)
        {
            return Task.FromException(new System.IO.IOException("disk full"));
        }

        Saved[id] = new SavedSnapshot(id, name, deck.Entries.Select(entry => entry.OracleId).ToArray(), deck);
        return Task.CompletedTask;
    }

    public Dictionary<Guid, GameRecord> Records { get; } = [];

    public Task<IReadOnlyList<string>> ListTagsAsync(CancellationToken cancellationToken = default) =>
        ListFails
            ? Task.FromException<IReadOnlyList<string>>(new InvalidOperationException("database is locked"))
            : Task.FromResult<IReadOnlyList<string>>(Saved.Values.SelectMany(saved => saved.Deck.Entries).SelectMany(entry => entry.Tags).Distinct().ToArray());

    public Task SaveRecordAsync(Guid id, GameRecord record, CancellationToken cancellationToken = default)
    {
        if (Fails)
        {
            return Task.FromException(new System.IO.IOException("disk full"));
        }

        Records[id] = record;
        return Task.CompletedTask;
    }

    public Task<SavedDeck?> LoadAsync(Guid id, CancellationToken cancellationToken = default) =>
        LoadFails
            ? Task.FromException<SavedDeck?>(new InvalidOperationException("database is locked"))
            : Task.FromResult(Saved.TryGetValue(id, out var saved) ? new SavedDeck(id, saved.Name, saved.Deck, Records.GetValueOrDefault(id)) : null);

    public Task<IReadOnlyList<DeckSummary>> ListAsync(CancellationToken cancellationToken = default) =>
        ListFails
            ? Task.FromException<IReadOnlyList<DeckSummary>>(new InvalidOperationException("no such column: FolderId"))
            : Task.FromResult<IReadOnlyList<DeckSummary>>(Saved.Values
            .Select(saved => new DeckSummary(
                saved.Id,
                saved.Name,
                new[] { saved.Deck.PrimaryCommander, saved.Deck.SecondaryCommander }.OfType<DeckCommander>().Select(commander => commander.Name).ToArray(),
                saved.Deck.EffectiveColorIdentity,
                Favorites.RankOf(saved.Id),
                DeckFolders.GetValueOrDefault(saved.Id)))
            .ToArray());
}

/// \brief Tag usage store fake: keeps the latest use per tag and deck in memory.
internal sealed class FakeTagUsageStore : ITagUsageStore
{
    private readonly Dictionary<(string Tag, Guid DeckId), TagUsage> _usages = [];

    public bool Fails { get; set; }

    public bool ListFails { get; set; }

    public IReadOnlyCollection<TagUsage> Usages => _usages.Values;

    public Task RecordAsync(TagUsage usage, CancellationToken cancellationToken = default)
    {
        if (Fails)
        {
            return Task.FromException(new System.IO.IOException("disk full"));
        }

        _usages[(usage.Tag, usage.DeckId)] = usage;
        _hidden.Remove(usage.Tag);
        return Task.CompletedTask;
    }

    private readonly HashSet<string> _hidden = new(StringComparer.Ordinal);

    public Task HideAsync(string tag, CancellationToken cancellationToken = default)
    {
        if (Fails)
        {
            return Task.FromException(new System.IO.IOException("disk full"));
        }

        var normalized = Tag.Parse(tag).Value;
        foreach (var key in _usages.Keys.Where(key => key.Tag == normalized).ToArray())
        {
            _usages.Remove(key);
        }

        _hidden.Add(normalized);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> ListHiddenAsync(CancellationToken cancellationToken = default) =>
        ListFails
            ? Task.FromException<IReadOnlyList<string>>(new InvalidOperationException("database is locked"))
            : Task.FromResult<IReadOnlyList<string>>(_hidden.Order(StringComparer.Ordinal).ToArray());

    public Task<IReadOnlyList<TagUsage>> ListAsync(CancellationToken cancellationToken = default) =>
        ListFails
            ? Task.FromException<IReadOnlyList<TagUsage>>(new InvalidOperationException("database is locked"))
            : Task.FromResult<IReadOnlyList<TagUsage>>(_usages.Values.ToArray());
}

/// \brief Gives the seeds 101, 102, … and remembers them.
internal sealed class FakeSeedSource : IPlaytestSeedSource
{
    public List<int> Given { get; } = [];

    public int NextSeed()
    {
        Given.Add(101 + Given.Count);
        return Given[^1];
    }
}

/// \brief Knows the tokens some cards make, and remembers which cards it was asked about.
internal sealed class FakeDeckTokenCatalog : IDeckTokenCatalog
{
    private readonly Dictionary<string, List<DeckToken>> _tokens = new(StringComparer.OrdinalIgnoreCase);

    public List<string> AskedFor { get; } = [];

    private TaskCompletionSource? _hold;

    /// \brief Makes the catalog fail.
    public bool Fails { get; set; }

    /// \brief Holds the next answer until the returned source is completed.
    public TaskCompletionSource HoldNext() => _hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    /// \brief Forgets every token.
    public void Clear() => _tokens.Clear();

    public void Add(string oracleId, DeckToken token)
    {
        if (!_tokens.TryGetValue(oracleId, out var tokens))
        {
            _tokens[oracleId] = tokens = [];
        }

        tokens.Add(token);
    }

    public async Task<IReadOnlyList<DeckToken>> FindTokensAsync(IReadOnlyCollection<string> oracleIds, CancellationToken cancellationToken = default)
    {
        AskedFor.AddRange(oracleIds);
        IReadOnlyList<DeckToken> found = oracleIds.SelectMany(id => _tokens.GetValueOrDefault(id) ?? []).Distinct().OrderBy(token => token.Name).ToArray();
        if (_hold is { } hold)
        {
            _hold = null;
            await hold.Task;
        }

        return Fails ? throw new InvalidOperationException("catalog unavailable") : found;
    }
}

/// \brief Hidden gems fake: the gems a test sets, or a failure.
internal sealed class FakeHiddenGemSource : IHiddenGemSource
{
    public HiddenGemCollection Gems { get; set; } = HiddenGemCollection.Empty;

    public Exception? Failure { get; set; }

    public int Loads { get; private set; }

    public Task<HiddenGemCollection> LoadAsync(CancellationToken cancellationToken = default)
    {
        Loads++;
        return Failure is null ? Task.FromResult(Gems) : Task.FromException<HiddenGemCollection>(Failure);
    }
}

/// \brief Mana costs set by the test, by oracle id.
internal sealed class FakeManaCostSource : ICardManaCostSource
{
    public Dictionary<string, string> Costs { get; } = new(StringComparer.Ordinal);

    public Task<IReadOnlyDictionary<string, string>> GetManaCostsAsync(IReadOnlyCollection<string> oracleIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<string, string>>(oracleIds.Where(Costs.ContainsKey).ToDictionary(id => id, id => Costs[id]));

    public Dictionary<string, string> Produced { get; } = new(StringComparer.Ordinal);

    public Task<IReadOnlyDictionary<string, string>> GetProducedManaAsync(IReadOnlyCollection<string> oracleIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<string, string>>(oracleIds.Where(Produced.ContainsKey).ToDictionary(id => id, id => Produced[id]));
}

/// \brief Bans given by the test.
internal sealed class FakeLegalitySource : ICardLegalitySource
{
    public Dictionary<string, CardBan> Bans { get; } = new(StringComparer.Ordinal);

    public bool Fails { get; set; }

    public Task<IReadOnlyDictionary<string, CardBan>> GetBansAsync(IReadOnlyCollection<string> oracleIds, CancellationToken cancellationToken = default) =>
        Fails
            ? Task.FromException<IReadOnlyDictionary<string, CardBan>>(new System.IO.IOException("disk"))
            : Task.FromResult<IReadOnlyDictionary<string, CardBan>>(Bans);
}

/// \brief Library backup fake: records what was asked.
internal sealed class FakeLibraryBackup : ILibraryBackup
{
    public List<string> Calls { get; } = [];

    public string? Folder { get; set; }

    public Exception? Failure { get; set; }

    public Task ExportAsync(string file, CancellationToken cancellationToken = default) => Record("export " + file);

    public async Task<LibraryRestored> RestoreAsync(string file, CancellationToken cancellationToken = default)
    {
        await Record("restore " + file);
        return new LibraryRestored(3, "previous.mtggit");
    }

    public Task<string?> GetAutomaticFolderAsync(CancellationToken cancellationToken = default) => Task.FromResult(Folder);

    public Task SetAutomaticFolderAsync(string? folder, CancellationToken cancellationToken = default)
    {
        Folder = folder;
        return Task.CompletedTask;
    }

    public async Task<string?> RunAutomaticAsync(CancellationToken cancellationToken = default)
    {
        await Record("automatic");
        return null;
    }

    private Task Record(string call)
    {
        Calls.Add(call);
        return Failure is null ? Task.CompletedTask : Task.FromException(Failure);
    }
}

/// \brief Similar cards given by the test, recording what was asked.
internal sealed class FakeScryLensService : IScryLensService
{
    private TaskCompletionSource? _hold;

    public List<ScryLensRequest> Requests { get; } = [];

    /// \brief The cards found; null when ScryLens does not know the asked card.
    public IReadOnlyList<SimilarCard>? Found { get; set; } = [];

    public Exception? Failure { get; set; }

    /// \brief Makes the next search wait.
    public TaskCompletionSource HoldNext() => _hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public async Task<IReadOnlyList<SimilarCard>?> RecommendAsync(ScryLensRequest request, CancellationToken cancellationToken = default)
    {
        Requests.Add(request);
        if (Failure is not null)
        {
            throw Failure;
        }

        if (_hold is { } hold)
        {
            _hold = null;
            await hold.Task;
        }

        return Found;
    }

    /// \brief The analysis given for every deck; each deck asked is recorded.
    public DeckAnalysis Analysis { get; set; } = new(new DeckBracket(2, "Bracket 2", []), [], [], [], [], new DeckCombos(0, 0, [], []), [], "2026-12-31");

    public List<ScryLensRequest> Analyzed { get; } = [];

    public Task<DeckAnalysis> AnalyzeAsync(ScryLensRequest request, CancellationToken cancellationToken = default)
    {
        Analyzed.Add(request);
        return Failure is null ? Task.FromResult(Analysis) : Task.FromException<DeckAnalysis>(Failure);
    }

    /// \brief The tags found; each text asked is recorded.
    public IReadOnlyList<ScryLensTag> Tags { get; set; } = [];

    public List<string> TagTexts { get; } = [];

    public Task<IReadOnlyList<ScryLensTag>> FindTagsAsync(string text, int limit, CancellationToken cancellationToken = default)
    {
        TagTexts.Add(text);
        return Task.FromResult<IReadOnlyList<ScryLensTag>>(Tags.Where(tag => tag.Slug.Contains(text)).Take(limit).ToArray());
    }
}

internal sealed class FakeSimilarityService : ICardSimilarityService
{
    private TaskCompletionSource? _hold;

    public List<SimilarCardsRequest> Requests { get; } = [];

    public IReadOnlyList<string> Effects { get; set; } = [];

    /// \brief The cards found; null when the catalog does not know the chosen card.
    public IReadOnlyList<SimilarCard>? Found { get; set; } = [];

    public Exception? Failure { get; set; }

    /// \brief Makes the next search wait; its result is the one set when it was asked.
    public TaskCompletionSource HoldNext() => _hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public async Task<SimilarCards?> FindSimilarAsync(SimilarCardsRequest request, CancellationToken cancellationToken = default)
    {
        Requests.Add(request);
        var answer = Found is null ? null : new SimilarCards(Effects, Found);
        if (Failure is not null)
        {
            throw Failure;
        }

        if (_hold is { } hold)
        {
            _hold = null;
            await hold.Task;
        }

        return answer;
    }
}
