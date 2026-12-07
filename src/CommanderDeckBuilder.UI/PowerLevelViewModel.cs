using System.Diagnostics;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief A site that rates a deck's power level.
/// \details Neither site documents a way to pass a deck in the address, so the deck list goes through the clipboard.
/// \param Name The site name shown on screen.
/// \param Address The page where a deck list is pasted.
public sealed record PowerLevelSite(string Name, Uri Address)
{
    /// \brief Gets edhpowerlevel.com.
    public static PowerLevelSite EdhPowerLevel { get; } = new("EDH Power Level", new Uri("https://edhpowerlevel.com/"));

    /// \brief Gets commandersalt.com.
    public static PowerLevelSite CommanderSalt { get; } = new("Commander Salt", new Uri("https://www.commandersalt.com/"));

    /// \brief Gets every site, in the order of the header buttons.
    public static IReadOnlyList<PowerLevelSite> All { get; } = [EdhPowerLevel, CommanderSalt];
}

/// \brief Opens a power-level site with the open deck: the deck is copied as plain text and the site opens in the browser.
public sealed partial class PowerLevelViewModel : ObservableObject
{
    private readonly DeckSession _session;
    private readonly DeckExportService _exporter;
    private readonly IClipboard _clipboard;
    private readonly IBrowser _browser;

    /// \brief Creates the links.
    /// \param session Holds the open deck.
    /// \param exporter Writes the deck as plain text.
    /// \param clipboard Receives the deck list.
    /// \param browser Opens the site.
    public PowerLevelViewModel(DeckSession session, DeckExportService exporter, IClipboard clipboard, IBrowser browser)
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
    private void Open(PowerLevelSite? site)
    {
        if (site is null || _session.Deck is not { } deck)
        {
            return;
        }

        try
        {
            _clipboard.SetText(_exporter.ToPlainText(deck));
            Status = $"Deck list copied: paste it on {site.Name}.";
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
