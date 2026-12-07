using System.Diagnostics;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief How a deck list is written for a site.
public enum DeckListFormat
{
    /// \brief "1 Sol Ring" lines: Commanders and Mainboard.
    PlainText,

    /// \brief Moxfield lines with printings, tags and every zone.
    Moxfield,
}

/// \brief A site the open deck can be taken to.
/// \details None of them takes a deck in the address, so the deck list goes through the clipboard.
/// \param Name The site name shown on screen.
/// \param Address The page where the deck list is pasted.
/// \param Format How the deck list is written for it.
/// \param PasteHint What to do on the site once it is open.
public sealed record DeckSite(string Name, Uri Address, DeckListFormat Format, string PasteHint)
{
    /// \brief Gets edhpowerlevel.com (power level of the deck).
    public static DeckSite EdhPowerLevel { get; } =
        new("EDH Power Level", new Uri("https://edhpowerlevel.com/"), DeckListFormat.PlainText, "paste it on EDH Power Level");

    /// \brief Gets Moxfield, where the deck is created from the pasted list.
    public static DeckSite Moxfield { get; } =
        new("Moxfield", new Uri("https://moxfield.com/decks/personal"), DeckListFormat.Moxfield, "on Moxfield choose Create Deck > Import and paste it");

    /// \brief Gets every site, in the order of the header buttons.
    public static IReadOnlyList<DeckSite> All { get; } = [EdhPowerLevel, Moxfield];
}

/// \brief Takes the open deck to a site: the deck list is copied in the site's format and the site opens in the browser.
public sealed partial class DeckLinksViewModel : ObservableObject
{
    private readonly DeckSession _session;
    private readonly DeckExportService _exporter;
    private readonly IClipboard _clipboard;
    private readonly IBrowser _browser;

    /// \brief Creates the links.
    /// \param session Holds the open deck.
    /// \param exporter Writes the deck list.
    /// \param clipboard Receives the deck list.
    /// \param browser Opens the site.
    public DeckLinksViewModel(DeckSession session, DeckExportService exporter, IClipboard clipboard, IBrowser browser)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(exporter);
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(browser);
        _session = session;
        _exporter = exporter;
        _clipboard = clipboard;
        _browser = browser;
    }

    /// \brief Gets what the user has to do next on the site, or null.
    [ObservableProperty]
    private string? _status;

    [RelayCommand]
    private async Task OpenAsync(DeckSite? site)
    {
        if (site is null || _session.Deck is not { } deck)
        {
            return;
        }

        var list = site.Format == DeckListFormat.Moxfield ? await _exporter.ToMoxfieldAsync(deck) : _exporter.ToPlainText(deck);
        try
        {
            _clipboard.SetText(list);
            Status = $"Deck list copied: {site.PasteHint}.";
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Status = $"The clipboard is busy: copy the deck with Export… and paste it on {site.Name}.";
        }

        _browser.Open(site.Address);
    }
}

/// \brief Opens web pages (an interface so view models stay testable).
public interface IBrowser
{
    /// \brief Opens an address in the default browser.
    /// \param address The page.
    void Open(Uri address);
}

/// \brief The default browser of the system.
public sealed class SystemBrowser : IBrowser
{
    /// <inheritdoc />
    public void Open(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);
        Process.Start(new ProcessStartInfo(address.AbsoluteUri) { UseShellExecute = true })?.Dispose();
    }
}
