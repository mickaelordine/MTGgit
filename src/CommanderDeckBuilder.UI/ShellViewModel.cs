using CommunityToolkit.Mvvm.ComponentModel;

namespace CommanderDeckBuilder.UI;

/// \brief The window: switches between the Home and the deck builder, and owns the app-wide footer.
public sealed partial class ShellViewModel : ObservableObject
{
    private readonly DeckSession _session;

    /// \brief Creates the shell on the Home page.
    /// \param home The deck library page.
    /// \param builder The deck builder page.
    /// \param session The open-deck session.
    /// \param settings The application settings (base theme).
    /// \param catalogSync The startup Scryfall catalog sync.
    /// \param playtest The playtest table.
    /// \param updates The newer releases of the app (banner and version in the footer).
    public ShellViewModel(
        HomeViewModel home,
        MainWindowViewModel builder,
        DeckSession session,
        SettingsViewModel settings,
        CatalogSyncViewModel catalogSync,
        PlaytestViewModel playtest,
        AppUpdateViewModel updates)
    {
        ArgumentNullException.ThrowIfNull(home);
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(catalogSync);
        ArgumentNullException.ThrowIfNull(playtest);
        ArgumentNullException.ThrowIfNull(updates);
        Updates = updates;
        Home = home;
        Builder = builder;
        _session = session;
        Settings = settings;
        CatalogSync = catalogSync;
        Playtest = playtest;
        Home.DeckOpened += (_, _) => CurrentPage = Builder;
        Builder.BackRequested += (_, _) => ShowHome();
        Builder.PlaytestRequested += (_, _) => ShowPlaytest();
        Playtest.BackRequested += (_, _) => CurrentPage = Builder;
        CurrentPage = Home;
    }

    /// \brief Reads the deck library for the first time; called once the window is shown, so creating the shell does no I/O.
    public void Start() => Home.Refresh();

    /// \brief Gets the deck library page.
    public HomeViewModel Home { get; }

    /// \brief Gets the deck builder page.
    public MainWindowViewModel Builder { get; }

    /// \brief Gets the playtest table.
    public PlaytestViewModel Playtest { get; }

    /// \brief Gets the application settings.
    public SettingsViewModel Settings { get; }

    /// \brief Gets the newer releases of the app (update banner, version in the footer).
    public AppUpdateViewModel Updates { get; }

    /// \brief Gets the Scryfall catalog sync state (footer).
    public CatalogSyncViewModel CatalogSync { get; }

    /// \brief Gets the page shown in the window.
    [ObservableProperty]
    private object? _currentPage;

    /// \brief Gets whether the deck builder is shown (Commit button and save state in the footer).
    public bool IsBuilderShown => ReferenceEquals(CurrentPage, Builder);

    partial void OnCurrentPageChanged(object? value) => OnPropertyChanged(nameof(IsBuilderShown));

    private void ShowPlaytest()
    {
        if (_session.Deck is { } deck)
        {
            Playtest.Start(deck);
            CurrentPage = Playtest;
        }
    }

    private void ShowHome()
    {
        _session.Close();
        CurrentPage = Home;
        Home.Refresh();
    }
}
