using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief After an update, a "What's new" banner lists the changes until it is dismissed (round 11, R1).
public sealed class WhatsNewBannerTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public async Task AnUpdatedAppShowsTheChangesSinceTheLastSeenVersion()
    {
        var (whatsNew, store) = Create(current: "0.1.4", lastSeen: "0.1.2");

        await whatsNew.CheckAsync();

        Assert.True(whatsNew.IsShown);
        Assert.Equal(["0.1.4", "0.1.3"], whatsNew.Releases.Select(release => release.Version));
        Assert.Equal("0.1.2", store.LastSeen); // not seen until dismissed
    }

    [Fact]
    public async Task GotItHidesTheBannerAndRemembersTheVersion()
    {
        var (whatsNew, store) = Create(current: "0.1.4", lastSeen: "0.1.2");
        await whatsNew.CheckAsync();

        await whatsNew.DismissCommand.ExecuteAsync(null);

        Assert.False(whatsNew.IsShown);
        Assert.Equal("0.1.4", store.LastSeen);
    }

    [Fact]
    public async Task NothingNewShowsNoBannerButRemembersTheVersion()
    {
        var (whatsNew, store) = Create(current: "0.1.4", lastSeen: "0.1.4", notes: [new("0.1.3", ["Three"])]);

        await whatsNew.CheckAsync();

        Assert.False(whatsNew.IsShown);
        Assert.Equal("0.1.4", store.LastSeen);
    }

    [Fact]
    public async Task ADevelopmentRunShowsNothing()
    {
        var (whatsNew, store) = Create(current: "0.1.4", lastSeen: "0.1.2", installed: false);

        await whatsNew.CheckAsync();

        Assert.False(whatsNew.IsShown);
        Assert.Equal("0.1.2", store.LastSeen);
    }

    [Fact]
    public async Task UnreadableNotesOrStoreNeverBreakTheStart()
    {
        var (whatsNew, store) = Create(current: "0.1.4", lastSeen: "0.1.2");
        store.Fails = true;

        await whatsNew.CheckAsync();
        await whatsNew.DismissCommand.ExecuteAsync(null);

        Assert.False(whatsNew.IsShown);
    }

    [Fact]
    public void TheMainWindowShowsTheBannerWithItsChangesAndGotIt()
    {
        var window = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/MainWindow.xaml"));

        Assert.Contains(window.Descendants(Presentation + "Border"), border => (string?)border.Attribute("Visibility") == "{Binding WhatsNew.IsShown, Converter={StaticResource BoolToVisibility}}");
        Assert.Contains(window.Descendants(Presentation + "ItemsControl"), items => (string?)items.Attribute("ItemsSource") == "{Binding WhatsNew.Releases}");
        Assert.Contains(window.Descendants(Presentation + "Button"), button => (string?)button.Attribute("Command") == "{Binding WhatsNew.DismissCommand}");
    }

    private static (WhatsNewViewModel WhatsNew, FakeWhatsNewStore Store) Create(string current, string? lastSeen, bool installed = true, ReleaseNote[]? notes = null)
    {
        var store = new FakeWhatsNewStore { LastSeen = lastSeen };
        var source = new FakeReleaseNotesSource(notes ?? [new("0.1.5", ["Five"]), new("0.1.4", ["Four"]), new("0.1.3", ["Three"]), new("0.1.2", ["Two"])]);
        var updates = new FakeAppUpdateService { CurrentVersion = current, IsInstalled = installed };
        return (new WhatsNewViewModel(source, store, updates), store);
    }
}

internal sealed class FakeWhatsNewStore : IWhatsNewStore
{
    public string? LastSeen { get; set; }

    public bool Fails { get; set; }

    public Task<string?> GetLastSeenVersionAsync(CancellationToken cancellationToken = default) =>
        Fails ? Task.FromException<string?>(new System.IO.IOException("disk")) : Task.FromResult(LastSeen);

    public Task SetLastSeenVersionAsync(string version, CancellationToken cancellationToken = default)
    {
        if (Fails)
        {
            return Task.FromException(new System.IO.IOException("disk"));
        }

        LastSeen = version;
        return Task.CompletedTask;
    }
}

internal sealed class FakeReleaseNotesSource(IReadOnlyList<ReleaseNote> notes) : IReleaseNotesSource
{
    public Task<IReadOnlyList<ReleaseNote>> LoadAsync(CancellationToken cancellationToken = default) => Task.FromResult(notes);
}
