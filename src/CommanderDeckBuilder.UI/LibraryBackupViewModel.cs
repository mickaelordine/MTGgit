using System.Globalization;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The Backup dialog: export and restore the whole library, and the folder of the automatic copies.
public sealed partial class LibraryBackupViewModel : ObservableObject
{
    private readonly ILibraryBackup _backup;
    private readonly IDialogService _dialogs;
    private readonly TagColorBook _tagColors;
    private readonly TimeProvider _time;

    /// \brief Creates the view model.
    /// \param backup Writes and reads the backups.
    /// \param dialogs Asks the files, the folder and the confirmation.
    /// \param tagColors The tag colors, read again after a restore.
    /// \param time Gives the date in the suggested file name.
    public LibraryBackupViewModel(ILibraryBackup backup, IDialogService dialogs, TagColorBook tagColors, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(backup);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(tagColors);
        ArgumentNullException.ThrowIfNull(time);
        _backup = backup;
        _dialogs = dialogs;
        _tagColors = tagColors;
        _time = time;
    }

    /// \brief Gets the folder of the automatic backups, or null when they are off.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAutomatic), nameof(AutomaticText))]
    private string? _automaticFolder;

    /// \brief Gets whether automatic backups are on.
    public bool IsAutomatic => AutomaticFolder is not null;

    /// \brief Gets the state of the automatic backups in words.
    public string AutomaticText => AutomaticFolder is { } folder ? $"On: one copy a day in {folder}" : "Off";

    /// \brief Gets the outcome of the last action, or null.
    [ObservableProperty]
    private string? _status;

    /// \brief Gets why the last action failed, or null.
    [ObservableProperty]
    private string? _error;

    /// \brief Gets why the last automatic backup failed, or null (also shown on the Home).
    [ObservableProperty]
    private string? _automaticError;

    /// \brief Reads the settings before the dialog is shown.
    public Task LoadAsync() => TryAsync(async () =>
    {
        AutomaticFolder = await _backup.GetAutomaticFolderAsync();
        return null;
    });

    /// \brief Makes today's automatic backup when it is due (at startup); never throws.
    public async Task RunAutomaticAsync()
    {
        try
        {
            await _backup.RunAutomaticAsync();
            AutomaticError = null;
        }
        catch (Exception exception)
        {
            AutomaticError = $"The automatic backup failed: {exception.Message}";
        }
    }

    /// \brief Asks where, then writes the whole library to a file.
    [RelayCommand]
    private Task ExportAsync() => TryAsync(async () =>
    {
        var name = $"MTGgit library {_time.GetLocalNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
        if (_dialogs.AskSaveBackup(name) is not { } file)
        {
            return null;
        }

        await _backup.ExportAsync(file);
        return $"Library saved to {file}";
    });

    /// \brief Asks the file and a confirmation, then replaces the whole library.
    [RelayCommand]
    private Task RestoreAsync() => TryAsync(async () =>
    {
        if (_dialogs.AskOpenBackup() is not { } file
            || !_dialogs.Confirm(
                "Restore the library",
                $"Replace your whole library (decks, folders, tags and history) with the one in {file}? A copy of the current library is kept first."))
        {
            return null;
        }

        var restored = await _backup.RestoreAsync(file);
        await _tagColors.ReloadAsync();
        return $"{restored.Decks} deck{(restored.Decks == 1 ? string.Empty : "s")} restored. The library there was is in {restored.PreviousLibrary}";
    });

    /// \brief Asks the folder of the automatic backups and makes the first one right away.
    [RelayCommand]
    private Task ChooseFolderAsync() => TryAsync(async () =>
    {
        if (_dialogs.AskDirectory("Folder of the automatic backups", AutomaticFolder) is not { } folder)
        {
            return null;
        }

        await _backup.SetAutomaticFolderAsync(folder);
        AutomaticFolder = folder;
        await RunAutomaticAsync();
        return null;
    });

    /// \brief Turns the automatic backups off; the copies already made stay.
    [RelayCommand]
    private Task TurnOffAsync() => TryAsync(async () =>
    {
        await _backup.SetAutomaticFolderAsync(null);
        AutomaticFolder = null;
        AutomaticError = null;
        return null;
    });

    /// \brief Runs an action giving its outcome (null: nothing to say); a failure is shown, never thrown.
    private async Task TryAsync(Func<Task<string?>> action)
    {
        Status = null;
        Error = null;
        try
        {
            Status = await action();
        }
        catch (Exception exception)
        {
            Error = exception.Message;
        }
    }
}
