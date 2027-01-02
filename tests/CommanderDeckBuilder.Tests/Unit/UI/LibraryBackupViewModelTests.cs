using System.IO;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief The Backup dialog and the automatic copy at startup.
public sealed class LibraryBackupViewModelTests
{
    private readonly UiHarness _harness = new();

    [Fact]
    public async Task ExportingAsksWhereWithADatedName()
    {
        var backup = _harness.CreateBackup();
        _harness.Dialogs.PickedPath = "D:/b.mtggit";

        await backup.ExportCommand.ExecuteAsync(null);

        Assert.StartsWith("MTGgit library ", _harness.Dialogs.SuggestedName);
        Assert.Equal(["export D:/b.mtggit"], _harness.Backup.Calls);
        Assert.Contains("D:/b.mtggit", backup.Status);
    }

    [Fact]
    public async Task ACancelledChoiceDoesNothing()
    {
        var backup = _harness.CreateBackup();

        await backup.ExportCommand.ExecuteAsync(null);
        await backup.RestoreCommand.ExecuteAsync(null);
        await backup.ChooseFolderCommand.ExecuteAsync(null);

        Assert.Empty(_harness.Backup.Calls);
        Assert.Null(backup.Status);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RestoringNeedsAConfirmation(bool confirmed)
    {
        var backup = _harness.CreateBackup();
        _harness.Dialogs.PickedPath = "b.mtggit";
        _harness.Dialogs.OnConfirm = (_, message) => message.Contains("whole library") && confirmed;

        await backup.RestoreCommand.ExecuteAsync(null);

        Assert.Equal(confirmed ? ["restore b.mtggit"] : [], _harness.Backup.Calls);
        Assert.Equal(confirmed, backup.Status?.Contains("previous.mtggit") == true);
    }

    [Fact]
    public async Task AFailureIsShown()
    {
        var backup = _harness.CreateBackup();
        _harness.Dialogs.PickedPath = "b.mtggit";
        _harness.Dialogs.OnConfirm = (_, _) => true;
        _harness.Backup.Failure = new InvalidDataException("This file is not an MTGgit backup.");

        await backup.RestoreCommand.ExecuteAsync(null);

        Assert.Equal(("This file is not an MTGgit backup.", null), (backup.Error, backup.Status));
    }

    [Fact]
    public async Task ChoosingAFolderTurnsTheAutomaticBackupOnAndMakesTheFirstOne()
    {
        var backup = _harness.CreateBackup();
        _harness.Dialogs.PickedPath = "D:/OneDrive";

        await backup.ChooseFolderCommand.ExecuteAsync(null);
        Assert.Equal(("D:/OneDrive", true), (_harness.Backup.Folder, backup.IsAutomatic));
        Assert.Equal(["automatic"], _harness.Backup.Calls);

        await backup.TurnOffCommand.ExecuteAsync(null);
        Assert.Null(_harness.Backup.Folder);
        Assert.Equal("Off", backup.AutomaticText);
    }

    [Fact]
    public async Task AFailedAutomaticBackupIsReportedAndNeverThrows()
    {
        var backup = _harness.CreateBackup();
        _harness.Backup.Failure = new IOException("no such drive");

        await backup.RunAutomaticAsync();

        Assert.Equal("The automatic backup failed: no such drive", backup.AutomaticError);
    }

    [Fact]
    public async Task TheHomeReloadsTheLibraryAfterTheDialog()
    {
        var shell = _harness.CreateShell();
        await shell.Home.Loading;
        _harness.Backup.Folder = "D:/OneDrive";
        string? shown = null;
        _harness.Dialogs.OnBackup = backup => 
        {
            shown = backup.AutomaticText;
            _harness.Decks.ListFails = true; // seen only by a reload
        };

        await shell.Home.ShowBackupCommand.ExecuteAsync(null);

        Assert.Contains("D:/OneDrive", shown);
        Assert.NotNull(shell.Home.ErrorMessage);
    }
}
