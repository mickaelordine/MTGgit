using Microsoft.Extensions.DependencyInjection;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;
using System.Net.Http;
using System.Windows;

namespace CommanderDeckBuilder.UI;

/// \brief Builds the application's dependency-injection service provider.
public static class AppHost
{
    /// \brief Registers application services and creates the service provider.
    /// \return The configured dependency-injection service provider.
    public static ServiceProvider CreateServiceProvider()
    {
        var services = new ServiceCollection();
        services.AddSingleton<LocalStoragePaths>();
        services.AddSingleton<SqliteDatabaseInitializer>();
        services.AddSingleton<OracleCardSearchRepository>();
        services.AddSingleton<ICardSearchService, CardSearchService>();
        services.AddSingleton<IPrintingService, PrintingService>();
        services.AddSingleton<HttpClient>();
        services.AddSingleton<IImageCacheService, ImageCacheService>();
        services.AddSingleton<IColorIdentityThemeService>(_ => new ColorIdentityThemeService(ApplicationResources()));
        services.AddSingleton<IBaseThemeService>(_ => new BaseThemeService(ApplicationResources()));
        services.AddSingleton<ScryfallBulkMetadataClient>();
        services.AddSingleton<IScryfallSyncService, ScryfallSyncService>();
        services.AddSingleton<CatalogSyncViewModel>();
        services.AddSingleton<IAppUpdateService, VelopackUpdateService>();
        services.AddSingleton<AppUpdateViewModel>();
        services.AddSingleton<IReleaseNotesSource, EmbeddedReleaseNotesSource>();
        services.AddSingleton<IWhatsNewStore, FileWhatsNewStore>();
        services.AddSingleton<WhatsNewViewModel>();
        services.AddSingleton<IDeckRepository, SqliteDeckRepository>();
        services.AddSingleton<ITagUsageStore, SqliteTagUsageStore>();
        services.AddSingleton<ITagColorStore, SqliteTagColorStore>();
        services.AddSingleton<TagColorBook>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<IDeckHistoryStore, SqliteDeckHistoryStore>();
        services.AddSingleton<IDeckDiffService, DeckDiffService>();
        services.AddSingleton<IDeckVersionControlService, DeckVersionControlService>();
        services.AddSingleton<IDeckBranchService, DeckBranchService>();
        services.AddSingleton<DeckSession>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<CardPreviewViewModel>();
        services.AddSingleton<CardSearchViewModel>();
        services.AddSingleton<DialogHost>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddTransient<PrintingSelectorViewModel>();
        services.AddSingleton<Func<PrintingSelectorViewModel>>(provider => provider.GetRequiredService<PrintingSelectorViewModel>);
        services.AddSingleton<DeckZonesViewModel>();
        services.AddSingleton<ITagSuggestionService, TagSuggestionService>();
        services.AddSingleton<TagEditorViewModel>();
        services.AddSingleton<MainWindowViewModel>();
        services.AddTransient<NewDeckViewModel>();
        services.AddSingleton<Func<NewDeckViewModel>>(provider => provider.GetRequiredService<NewDeckViewModel>);
        services.AddSingleton<IDeckCardCatalog, SqliteDeckCardCatalog>();
        services.AddSingleton<IDeckTokenCatalog, SqliteDeckTokenCatalog>();
        services.AddSingleton<ICardManaCostSource, SqliteCardManaCostSource>();
        services.AddSingleton<ICardLegalitySource, SqliteCardLegalitySource>();
        services.AddSingleton<DeckInfoViewModel>();
        services.AddSingleton<ICardSimilarityService, CardSimilarityService>();
        services.AddSingleton<SimilarCardsViewModel>();
        services.AddSingleton<IScryLensService, ScryLensService>();
        services.AddSingleton<ScryLensCardsViewModel>();
        services.AddSingleton<SuggestedCardsViewModel>();
        services.AddSingleton<DeckAnalysisViewModel>();
        services.AddSingleton<IBackgroundDownload, ScryfallTagSyncService>();
        services.AddSingleton<DeckImportService>();
        services.AddSingleton<DeckExportService>();
        services.AddSingleton<IClipboard, WpfClipboard>();
        services.AddSingleton<IBrowser, SystemBrowser>();
        services.AddSingleton<DeckLinksViewModel>();
        services.AddTransient<ImportDeckViewModel>();
        services.AddSingleton<Func<ImportDeckViewModel>>(provider => provider.GetRequiredService<ImportDeckViewModel>);
        services.AddTransient<ExportDeckViewModel>();
        services.AddSingleton<Func<ExportDeckViewModel>>(provider => provider.GetRequiredService<ExportDeckViewModel>);
        services.AddTransient<BulkEditViewModel>();
        services.AddSingleton<Func<BulkEditViewModel>>(provider => provider.GetRequiredService<BulkEditViewModel>);
        services.AddTransient<HistoryViewModel>();
        services.AddSingleton<Func<HistoryViewModel>>(provider => provider.GetRequiredService<HistoryViewModel>);
        services.AddTransient<BranchesViewModel>();
        services.AddSingleton<Func<BranchesViewModel>>(provider => provider.GetRequiredService<BranchesViewModel>);
        services.AddSingleton<ILibraryBackup, SqliteLibraryBackup>();
        services.AddSingleton<LibraryBackupViewModel>();
        services.AddSingleton<HomeViewModel>();
        services.AddSingleton<IPlaytestSeedSource, RandomPlaytestSeedSource>();
        services.AddSingleton<PlaytestViewModel>();
        services.AddSingleton<IHiddenGemSource, EmbeddedHiddenGemSource>();
        services.AddSingleton<HiddenGemsViewModel>();
        services.AddSingleton<ShellViewModel>();
        services.AddSingleton<MainWindow>();
        return services.BuildServiceProvider();
    }

    /// \brief The application resources the theme services write to; a detached dictionary when no WPF application runs (tests).
    private static ResourceDictionary ApplicationResources() =>
        Application.Current?.Resources ?? new ResourceDictionary();
}
