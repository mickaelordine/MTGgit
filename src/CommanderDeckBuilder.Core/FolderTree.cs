namespace CommanderDeckBuilder.Core;

/// \brief A folder of the deck library; folders nest (ParentId null = top level).
/// \param Id The folder identifier.
/// \param Name The folder name.
/// \param ParentId The containing folder, or null at the top level.
/// \exception ArgumentException Thrown when the name is blank (also through `with`).
public sealed record DeckFolder(Guid Id, string Name, Guid? ParentId)
{
    private readonly string _name = NormalizeName(Name);

    /// \brief Gets the folder name, trimmed and never blank.
    public string Name
    {
        get => _name;
        init => _name = NormalizeName(value);
    }

    private static string NormalizeName(string? name) =>
        string.IsNullOrWhiteSpace(name)
            ? throw new ArgumentException("A folder needs a name.")
            : name.Trim();
}

/// \brief The folder hierarchy of the deck library: listing, paths and the rules for moving folders.
public sealed class FolderTree
{
    /// \brief The name of the library root.
    public const string RootName = "All decks";

    private readonly Dictionary<Guid, DeckFolder> _folders;

    /// \brief Builds the tree.
    /// \param folders Every folder of the library.
    public FolderTree(IEnumerable<DeckFolder> folders)
    {
        ArgumentNullException.ThrowIfNull(folders);
        _folders = folders.ToDictionary(folder => folder.Id);
    }

    /// \brief Gets every folder, in no particular order.
    public IReadOnlyCollection<DeckFolder> Folders => _folders.Values;

    /// \brief Gets the sub-folders of a folder, by name.
    /// \param parentId The folder, or null for the top level.
    /// \return The sub-folders.
    public IReadOnlyList<DeckFolder> ChildrenOf(Guid? parentId) =>
        _folders.Values
            .Where(folder => folder.ParentId == parentId)
            .OrderBy(folder => folder.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();

    /// \brief Gets the folders from the top level down to a folder (the breadcrumb, root excluded).
    /// \param folderId The folder, or null for the root.
    /// \return The path; empty for the root.
    public IReadOnlyList<DeckFolder> PathTo(Guid? folderId)
    {
        var path = new List<DeckFolder>();
        for (var id = folderId; id is { } current && _folders.TryGetValue(current, out var folder); id = folder.ParentId)
        {
            path.Insert(0, folder);
        }

        return path;
    }

    /// \brief Gets the display path of a folder ("cEDH / Turbo"), or the root name.
    /// \param folderId The folder, or null for the root.
    /// \return The display path.
    public string PathName(Guid? folderId)
    {
        var path = PathTo(folderId);
        return path.Count == 0 ? RootName : string.Join(" / ", path.Select(folder => folder.Name));
    }

    /// \brief Determines whether a folder can move under another one.
    /// \param folderId The folder to move.
    /// \param newParentId The destination, or null for the top level.
    /// \return False when the destination is the folder itself or one of its descendants.
    public bool CanMove(Guid folderId, Guid? newParentId) =>
        newParentId is null || PathTo(newParentId).All(folder => folder.Id != folderId);

    /// \brief Moves a folder under another one.
    /// \param folderId The folder to move (it must exist).
    /// \param newParentId The destination, or null for the top level.
    /// \return The folder with its new parent.
    /// \exception InvalidOperationException Thrown when the destination is the folder itself or one of its descendants.
    public DeckFolder Move(Guid folderId, Guid? newParentId)
    {
        var folder = _folders[folderId];
        return CanMove(folderId, newParentId)
            ? folder with { ParentId = newParentId }
            : throw new InvalidOperationException($"{folder.Name} cannot move into itself or one of its sub-folders.");
    }

    /// \brief Finds a folder.
    /// \param folderId The folder identifier.
    /// \return The folder, or null when it does not exist.
    public DeckFolder? Find(Guid folderId) => _folders.GetValueOrDefault(folderId);
}
