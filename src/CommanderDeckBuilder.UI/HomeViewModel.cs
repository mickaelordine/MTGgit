using System.Collections.ObjectModel;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief One deck of the Home list.
/// \param Id The library identifier of the deck.
/// \param Name The deck name.
/// \param Commanders The Commander names ("A + B").
/// \param IdentityName The identity name ("Esper", "Yore"...).
/// \param Colors The identity colors in WUBRG order (mana pips).
/// \param FavoriteRank The favorite rank (1 to 5), or null.
/// \param FolderId The folder holding the deck, or null at the top level.
public sealed record DeckListItem(
    Guid Id,
    string Name,
    string Commanders,
    string IdentityName,
    IReadOnlyList<char> Colors,
    int? FavoriteRank = null,
    Guid? FolderId = null)
{
    /// \brief Gets whether the deck is starred.
    public bool IsFavorite => FavoriteRank is not null;

    /// \brief Builds the list row of a library deck.
    /// \param summary The library summary.
    /// \return The row.
    public static DeckListItem From(DeckSummary summary)
    {
        ArgumentNullException.ThrowIfNull(summary);
        return new DeckListItem(
            summary.Id,
            summary.Name,
            CommanderTitle.Join(summary.CommanderNames),
            ColorIdentityName.For(summary.Identity),
            summary.Identity.ColorsInWubrgOrder(),
            summary.FavoriteRank,
            summary.FolderId);
    }
}

/// \brief One folder shown on the Home (a sub-folder or a breadcrumb step; Id null = all decks).
/// \param Id The folder, or null for the root.
/// \param Name The folder name.
public sealed record FolderListItem(Guid? Id, string Name);

/// \brief A destination offered by "Move to…".
/// \param Id The folder, or null for the root.
/// \param Path The display path ("cEDH / Turbo").
public sealed record FolderChoice(Guid? Id, string Path);

/// \brief The start page: the deck library organized in folders, the favorite decks, and the creation of new decks.
public sealed partial class HomeViewModel : ObservableObject
{
    private readonly IDeckRepository _decks;
    private readonly DeckSession _session;
    private readonly IDialogService _dialogs;
    private readonly Func<NewDeckViewModel> _createNewDeck;
    private readonly Func<ImportDeckViewModel> _createImportDeck;
    private FavoriteRanking _favorites = FavoriteRanking.Empty;
    private FolderTree _folderTree = new([]);
    private IReadOnlyList<DeckListItem> _library = [];

    /// \brief Creates the Home over the deck library.
    /// \param decks The deck library.
    /// \param session The session a chosen or created deck is opened in.
    /// \param dialogs Opens the dialogs (new deck, folder name, folder choice).
    /// \param createNewDeck Creates a fresh dialog view model for each new deck.
    /// \param backup The library backup dialog.
    public HomeViewModel(
        IDeckRepository decks,
        DeckSession session,
        IDialogService dialogs,
        Func<NewDeckViewModel> createNewDeck,
        Func<ImportDeckViewModel> createImportDeck,
        LibraryBackupViewModel backup)
    {
        ArgumentNullException.ThrowIfNull(decks);
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(dialogs);
        ArgumentNullException.ThrowIfNull(createNewDeck);
        ArgumentNullException.ThrowIfNull(createImportDeck);
        ArgumentNullException.ThrowIfNull(backup);
        Backup = backup;
        _decks = decks;
        _session = session;
        _dialogs = dialogs;
        _createNewDeck = createNewDeck;
        _createImportDeck = createImportDeck;
    }

    /// \brief Gets the library backup (its dialog, and the failure of an automatic one).
    public LibraryBackupViewModel Backup { get; }

    /// \brief Raised after a deck was opened or created in the session (the shell shows the builder).
    public event EventHandler? DeckOpened;

    /// \brief Gets the decks of the current folder: favorites first by rank, then the others by name.
    public ObservableCollection<DeckListItem> Decks { get; } = [];

    /// \brief Gets the favorite decks of the whole library, rank 1 first (the "Favorite decks" panel).
    public ObservableCollection<DeckListItem> Favorites { get; } = [];

    /// \brief Gets the sub-folders of the current folder, by name.
    public ObservableCollection<FolderListItem> Folders { get; } = [];

    /// \brief Gets the path from the root ("All decks") to the current folder.
    public ObservableCollection<FolderListItem> Breadcrumb { get; } = [];

    /// \brief Gets the folder being shown, or null for the root.
    public Guid? CurrentFolderId { get; private set; }

    /// \brief Gets whether the current folder has a parent to go up to.
    public bool CanGoUp => CurrentFolderId is not null;

    /// \brief Gets the last list refresh.
    public Task Loading { get; private set; } = Task.CompletedTask;

    /// \brief Gets why the last library action failed or was refused, or null.
    [ObservableProperty]
    private string? _errorMessage;

    /// \brief Reloads the library.
    public void Refresh() => Loading = RefreshAsync();

    /// \brief Loads decks and folders; a failure is shown on the Home, never thrown.
    private async Task RefreshAsync()
    {
        try
        {
            var summaries = await _decks.ListAsync();
            var folders = await _decks.ListFoldersAsync();
            _library = summaries.Select(DeckListItem.From).ToArray();
            _folderTree = new FolderTree(folders);
            _favorites = FavoriteRanking.FromRanks(_library.Select(item => (item.Id, item.FavoriteRank)));
            ErrorMessage = null;
        }
        catch (Exception exception)
        {
            _library = [];
            _folderTree = new FolderTree([]);
            ErrorMessage = $"The deck library could not be read: {exception.Message}";
        }

        ShowFolder(CurrentFolderId);
    }

    /// \brief Shows a folder from the loaded library (the root when the folder no longer exists).
    private void ShowFolder(Guid? folderId)
    {
        CurrentFolderId = folderId is { } id && _folderTree.Find(id) is not null ? folderId : null;
        OnPropertyChanged(nameof(CurrentFolderId));
        OnPropertyChanged(nameof(CanGoUp));

        Breadcrumb.Clear();
        Breadcrumb.Add(new FolderListItem(null, FolderTree.RootName));
        foreach (var step in _folderTree.PathTo(CurrentFolderId))
        {
            Breadcrumb.Add(new FolderListItem(step.Id, step.Name));
        }

        Folders.Clear();
        foreach (var folder in _folderTree.ChildrenOf(CurrentFolderId))
        {
            Folders.Add(new FolderListItem(folder.Id, folder.Name));
        }

        Decks.Clear();
        foreach (var item in _favorites.Order(_library.Where(item => item.FolderId == CurrentFolderId), item => item.Id, item => item.Name))
        {
            Decks.Add(item);
        }

        Favorites.Clear();
        foreach (var favoriteId in _favorites.Decks)
        {
            Favorites.Add(_library.Single(item => item.Id == favoriteId));
        }
    }

    [RelayCommand]
    private async Task OpenAsync(DeckListItem? item)
    {
        if (item is null)
        {
            return;
        }

        SavedDeck? saved;
        try
        {
            saved = await _decks.LoadAsync(item.Id);
        }
        catch (Exception exception)
        {
            ErrorMessage = $"{item.Name} could not be opened: {exception.Message}";
            return;
        }

        if (saved is null)
        {
            ErrorMessage = $"{item.Name} no longer exists.";
            return;
        }

        ErrorMessage = null;
        await _session.OpenAsync(saved);
        DeckOpened?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private async Task NewDeckAsync()
    {
        var dialog = _createNewDeck();
        if (_dialogs.ShowNewDeck(dialog) && dialog.CanCreate)
        {
            await _session.CreateDeckAsync(dialog.Name, dialog.PrimaryCard!, dialog.SecondaryCard);
            DeckOpened?.Invoke(this, EventArgs.Empty);
        }
    }

    /// \brief Shows the import dialog; a deck it created is opened in the builder.
    [RelayCommand]
    private void ImportDeck()
    {
        var dialog = _createImportDeck();
        _dialogs.ShowImportDeck(dialog);
        if (dialog.DeckCreated)
        {
            DeckOpened?.Invoke(this, EventArgs.Empty);
        }
    }

    /// \brief Shows the library backup dialog, then reloads the library (it may have been restored).
    [RelayCommand]
    private async Task ShowBackupAsync()
    {
        await _session.PendingSave; // the deck just closed may still be being saved
        await Backup.LoadAsync();
        _dialogs.ShowBackup(Backup);
        Refresh();
        await Loading;
    }

    [RelayCommand]
    private Task OpenFolderAsync(FolderListItem? folder)
    {
        if (folder is not null)
        {
            ErrorMessage = null;
            ShowFolder(folder.Id);
        }

        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task UpAsync()
    {
        var parent = CurrentFolderId is { } id ? _folderTree.Find(id)?.ParentId : null;
        ShowFolder(parent);
        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task NewFolderAsync() =>
        ChangeLibraryAsync(
            () => _dialogs.AskText("New folder", string.Empty) is { } name
                ? _decks.SaveFolderAsync(new DeckFolder(Guid.NewGuid(), name, CurrentFolderId))
                : null,
            "The folder could not be saved");

    [RelayCommand]
    private Task RenameFolderAsync(FolderListItem? folder) =>
        ChangeLibraryAsync(
            () => FolderOf(folder) is { } existing && _dialogs.AskText("Rename folder", existing.Name) is { } name
                ? _decks.SaveFolderAsync(existing with { Name = name })
                : null,
            "The folder could not be saved");

    [RelayCommand]
    private Task DeleteFolderAsync(FolderListItem? folder) =>
        ChangeLibraryAsync(
            () => FolderOf(folder) is { } existing ? _decks.DeleteFolderAsync(existing.Id) : null,
            "The folder could not be deleted");

    [RelayCommand]
    private Task MoveFolderAsync(FolderListItem? folder) =>
        ChangeLibraryAsync(
            () => FolderOf(folder) is { } existing && ChooseDestination($"Move {existing.Name} to…") is { } destination
                ? _decks.SaveFolderAsync(_folderTree.Move(existing.Id, destination.Id))
                : null,
            "The folder could not be moved");

    [RelayCommand]
    private Task MoveDeckAsync(DeckListItem? deck) =>
        ChangeLibraryAsync(
            () => deck is not null && ChooseDestination($"Move {deck.Name} to…") is { } destination
                ? _decks.MoveDeckAsync(deck.Id, destination.Id)
                : null,
            "The deck could not be moved");

    /// \brief Whether a dragged deck can be dropped on a folder row or a breadcrumb step: a folder other than its own.
    /// \param deck The dragged deck.
    /// \param folder The folder under the mouse (Id null = all decks).
    /// \return True when dropping moves the deck.
    public bool CanDropDeck(DeckListItem? deck, FolderListItem? folder) =>
        deck is not null && folder is not null && deck.FolderId != folder.Id;

    /// \brief Moves a dropped deck into the folder it was dropped on (nothing when CanDropDeck is false).
    /// \param deck The dragged deck.
    /// \param folder The folder it was dropped on.
    public Task DropDeckAsync(DeckListItem? deck, FolderListItem? folder) =>
        CanDropDeck(deck, folder)
            ? ChangeLibraryAsync(() => _decks.MoveDeckAsync(deck!.Id, folder!.Id), "The deck could not be moved")
            : Task.CompletedTask;

    /// \brief Deletes a deck (cards and history included) after the user confirms.
    [RelayCommand]
    private Task DeleteDeckAsync(DeckListItem? deck) =>
        ChangeLibraryAsync(
            () => deck is not null && _dialogs.Confirm(
                    "Delete deck",
                    $"Delete \"{deck.Name}\"? Its cards and its whole history will be lost. This cannot be undone.")
                ? _decks.DeleteDeckAsync(deck.Id)
                : null,
            "The deck could not be deleted");

    [RelayCommand]
    private Task ToggleFavoriteAsync(DeckListItem? item) =>
        ChangeLibraryAsync(
            () => item is null
                ? null
                : _decks.SaveFavoritesAsync(item.IsFavorite ? _favorites.Unstar(item.Id) : _favorites.Star(item.Id)),
            "The favorites could not be saved");

    [RelayCommand]
    private Task MoveFavoriteUpAsync(DeckListItem? item) =>
        ChangeLibraryAsync(() => item is null ? null : _decks.SaveFavoritesAsync(_favorites.MoveUp(item.Id)), "The favorites could not be saved");

    [RelayCommand]
    private Task MoveFavoriteDownAsync(DeckListItem? item) =>
        ChangeLibraryAsync(() => item is null ? null : _decks.SaveFavoritesAsync(_favorites.MoveDown(item.Id)), "The favorites could not be saved");

    private DeckFolder? FolderOf(FolderListItem? item) =>
        item?.Id is { } id ? _folderTree.Find(id) : null;

    private FolderChoice? ChooseDestination(string title)
    {
        var choices = new[] { new FolderChoice(null, FolderTree.RootName) }
            .Concat(_folderTree.Folders
                .Select(folder => new FolderChoice(folder.Id, _folderTree.PathName(folder.Id)))
                .OrderBy(choice => choice.Path, StringComparer.CurrentCultureIgnoreCase))
            .ToArray();
        return _dialogs.ChooseFolder(title, choices);
    }

    /// \brief Runs a library change, then reloads; a refused change (rule) shows its reason, a failed save its error.
    /// \details Only Core library rules (favorite capacity, folder name, folder move) throw synchronously from `change`.
    /// \param change Starts the change, or returns null when the user cancelled.
    /// \param failure The message prefix for a failed save.
    private async Task ChangeLibraryAsync(Func<Task?> change, string failure)
    {
        Task? saving;
        try
        {
            saving = change();
        }
        catch (Exception refused) when (refused is ArgumentException or InvalidOperationException)
        {
            ErrorMessage = refused.Message;
            return;
        }

        if (saving is null)
        {
            return;
        }

        try
        {
            await saving;
        }
        catch (Exception exception)
        {
            ErrorMessage = $"{failure}: {exception.Message}";
            return;
        }

        Refresh();
        await Loading;
    }
}
