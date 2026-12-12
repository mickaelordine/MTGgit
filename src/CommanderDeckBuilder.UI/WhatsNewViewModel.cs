using System.Collections.ObjectModel;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The "What's new" banner: after an update, the changes of every release since the last one seen, until
/// "Got it" is clicked. A development run, or notes that cannot be read, show nothing and never fail.
public sealed partial class WhatsNewViewModel : ObservableObject
{
    private readonly IReleaseNotesSource _notes;
    private readonly IWhatsNewStore _store;
    private readonly IAppUpdateService _updates;

    /// \brief Creates the view model.
    /// \param notes The release notes shipped with the app.
    /// \param store Remembers the last version whose notes were seen.
    /// \param updates Gives the running version and whether the app is installed.
    public WhatsNewViewModel(IReleaseNotesSource notes, IWhatsNewStore store, IAppUpdateService updates)
    {
        ArgumentNullException.ThrowIfNull(notes);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(updates);
        _notes = notes;
        _store = store;
        _updates = updates;
    }

    /// \brief Gets whether the banner shows.
    [ObservableProperty]
    private bool _isShown;

    /// \brief Gets the releases listed by the banner, newest first.
    public ObservableCollection<ReleaseNote> Releases { get; } = [];

    /// \brief Decides at startup whether the banner shows; never throws.
    /// \return A task that completes when the check has finished or failed.
    public async Task CheckAsync()
    {
        if (!_updates.IsInstalled)
        {
            return;
        }

        try
        {
            var lastSeen = await _store.GetLastSeenVersionAsync();
            var shown = WhatsNew.ToShow(await _notes.LoadAsync(), lastSeen, _updates.CurrentVersion);
            Releases.Clear();
            foreach (var release in shown)
            {
                Releases.Add(release);
            }

            IsShown = Releases.Count > 0;
            if (!IsShown && lastSeen != _updates.CurrentVersion)
            {
                // Nothing to tell for this version: the next update lists what comes after it.
                await _store.SetLastSeenVersionAsync(_updates.CurrentVersion);
            }
        }
        catch (Exception)
        {
            // Notes or the store unreadable: the app works as it is; the next start tries again.
        }
    }

    /// \brief Hides the banner and remembers that the notes of the running version were seen.
    [RelayCommand]
    private async Task DismissAsync()
    {
        IsShown = false;
        try
        {
            await _store.SetLastSeenVersionAsync(_updates.CurrentVersion);
        }
        catch (Exception)
        {
            // Not remembered: the banner shows again at the next start.
        }
    }
}
