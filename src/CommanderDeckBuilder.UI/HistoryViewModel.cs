using System.Collections.ObjectModel;
using System.Globalization;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The category of a diff row, in the order they are shown.
public enum DiffSign
{
    /// \brief A card or copies added (green +).
    Added,

    /// \brief A card or copies removed (red −).
    Removed,

    /// \brief A card moved to another zone (amber →).
    Moved,

    /// \brief A card whose tags changed (blue ~).
    Changed,
}

/// \brief One row of the commit graph: a commit, or the uncommitted changes on top.
public sealed class HistoryRowViewModel
{
    private HistoryRowViewModel(DeckCommit? commit, string message, bool isHead)
    {
        Commit = commit;
        Message = message;
        IsHead = isHead;
    }

    /// \brief Gets the commit, or null for the uncommitted row.
    public DeckCommit? Commit { get; }

    /// \brief Gets the commit message ("Uncommitted changes" for the working copy).
    public string Message { get; }

    /// \brief Gets whether this row is the HEAD of the current branch (the badge with its name).
    public bool IsHead { get; }

    /// \brief Gets whether this row is the working copy (hollow dashed node).
    public bool IsUncommitted => Commit is null;

    /// \brief Gets the 7-character id, empty for the uncommitted row.
    public string ShortId => Commit?.ShortId ?? string.Empty;

    /// \brief Gets the local date and time of the commit, empty for the uncommitted row.
    public string Date => Commit?.TimestampUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) ?? string.Empty;

    /// \brief Gets whether the graph line starts at this row (nothing above).
    public bool IsFirst { get; private init; }

    /// \brief Gets whether the graph line ends at this row (nothing below).
    public bool IsLast { get; private init; }

    /// \brief Builds the rows: the uncommitted row (if any) then the commits, HEAD first.
    internal static IReadOnlyList<HistoryRowViewModel> Build(IReadOnlyList<DeckCommit> history, bool hasUncommittedChanges)
    {
        var rows = new List<(DeckCommit? Commit, string Message, bool IsHead)>();
        if (hasUncommittedChanges)
        {
            rows.Add((null, "Uncommitted changes", false));
        }

        rows.AddRange(history.Select((commit, index) => ((DeckCommit?)commit, commit.Message, index == 0)));
        return rows.Select((row, index) => new HistoryRowViewModel(row.Commit, row.Message, row.IsHead)
        {
            IsFirst = index == 0,
            IsLast = index == rows.Count - 1,
        }).ToArray();
    }
}

/// \brief One change of the diff inspector.
public sealed class DiffRowViewModel
{
    internal DiffRowViewModel(DiffSign sign, DeckZone zone, string text, DiffCard card)
    {
        Sign = sign;
        Zone = zone;
        Text = text;
        OracleId = card.OracleId;
        CardName = card.Name;
        PreviewPrintingId = card.PrintingId;
    }

    /// \brief Turns a diff into rows ordered by category, zone and card name (the view groups them by the first two).
    internal static IReadOnlyList<DiffRowViewModel> Of(DeckDiffResult diff)
    {
        var rows = new List<DiffRowViewModel>();
        rows.AddRange(diff.AddedCards.Select(change =>
            new DiffRowViewModel(DiffSign.Added, change.Zone, $"{change.Card.Name} ×{change.Quantity}", change.Card)));
        rows.AddRange(diff.RemovedCards.Select(change =>
            new DiffRowViewModel(DiffSign.Removed, change.Zone, $"{change.Card.Name} ×{change.Quantity}", change.Card)));
        rows.AddRange(diff.QuantityChangedCards.Select(change => new DiffRowViewModel(
            change.NewQuantity > change.OldQuantity ? DiffSign.Added : DiffSign.Removed,
            change.Zone,
            $"{change.Card.Name} {change.OldQuantity} → {change.NewQuantity}",
            change.Card)));
        rows.AddRange(diff.ZoneMovedCards.Select(change => new DiffRowViewModel(
            DiffSign.Moved,
            change.ToZone,
            $"{change.Card.Name}{(change.Quantity > 1 ? $" ×{change.Quantity}" : string.Empty)}: {change.FromZone} → {change.ToZone}",
            change.Card)));
        rows.AddRange(diff.TagsChangedCards.Select(change => new DiffRowViewModel(
            DiffSign.Changed,
            change.Zone,
            $"{change.Card.Name}: {string.Join(' ', change.AddedTags.Select(tag => "+" + tag).Concat(change.RemovedTags.Select(tag => "−" + tag)))}",
            change.Card)));
        return rows.OrderBy(row => row.Sign).ThenBy(row => row.Zone).ThenBy(row => row.CardName, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    /// \brief Gets the name of the card the row is about.
    public string CardName { get; }

    /// \brief Gets the printing shown when the row is clicked, or null.
    public string? PreviewPrintingId { get; }

    /// \brief Gets the category the row is listed under.
    public DiffSign Sign { get; }

    /// \brief Gets the zone the row is listed under (the zone a moved card ended in).
    public DeckZone Zone { get; }

    /// \brief Gets the description ("Sol Ring ×1", "Sol Ring: Mainboard → Sideboard").
    public string Text { get; }

    /// \brief Gets the card the row is about (used by Restore Card).
    public string OracleId { get; }

    /// \brief Gets the commit the row's button takes the card back to, or null when there is nothing to restore.
    public string? RestoreSourceId { get; internal set; }

    /// \brief Gets the label of the row's button: "Discard Change", "Restore Card" or "Undo Change".
    public string RestoreLabel { get; internal set; } = "Restore Card";
}

/// \brief The History window: SourceTree-style commit list, diff inspector and rollbacks of the open deck (#10).
public sealed partial class HistoryViewModel : ObservableObject
{
    private readonly DeckSession _session;
    private readonly IPrintingService _printings;
    private readonly IImageCacheService _images;
    private readonly IDialogService _dialogs;
    private long _previewVersion;
    private IReadOnlyList<DeckCommit> _history = [];

    /// \brief Creates the History view model.
    /// \param session The open deck and its history.
    /// \param printings The printing catalog (pictures of the clicked changes).
    /// \param images The local image cache.
    /// \param dialogs Asks the hard-reset confirmation.
    public HistoryViewModel(DeckSession session, IPrintingService printings, IImageCacheService images, IDialogService dialogs)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(printings);
        ArgumentNullException.ThrowIfNull(images);
        ArgumentNullException.ThrowIfNull(dialogs);
        _session = session;
        _printings = printings;
        _images = images;
        _dialogs = dialogs;
    }

    /// \brief Gets the graph rows, newest first.
    public ObservableCollection<HistoryRowViewModel> Rows { get; } = [];

    /// \brief Gets the changes of the selected row.
    public ObservableCollection<DiffRowViewModel> DiffRows { get; } = [];

    /// \brief Gets the branch whose history is shown.
    public string? BranchName => _session.CurrentBranch;

    /// \brief Gets the label of the hard reset.
    public string HardResetText => $"Reset '{BranchName}' to this Commit (Hard)";

    /// \brief Gets whether the selected row has a diff with nothing in it (e.g. an old commit that only switched printings).
    [ObservableProperty]
    private bool _hasNoChanges;

    /// \brief Gets or sets the change clicked in the diff inspector (its card is previewed).
    [ObservableProperty]
    private DiffRowViewModel? _selectedChange;

    /// \brief Gets the cached picture of the clicked change's card, or null.
    [ObservableProperty]
    private string? _previewImagePath;

    /// \brief Gets the name of the clicked change's card, or null.
    [ObservableProperty]
    private string? _previewCardName;

    /// \brief Gets the picture being loaded after the last click.
    public Task PendingPreview { get; private set; } = Task.CompletedTask;

    /// \brief Gets or sets the selected row.
    [ObservableProperty]
    private HistoryRowViewModel? _selectedRow;

    /// \brief Gets or sets whether a commit is compared with the working copy instead of its parent.
    [ObservableProperty]
    private bool _compareWithWorkingCopy;

    /// \brief Reloads the rows and keeps the selected commit when it still exists.
    public async Task RefreshAsync()
    {
        var selectedId = SelectedRow?.Commit?.Id;
        _history = await _session.GetHistoryAsync();
        var rows = HistoryRowViewModel.Build(_history, _session.HasUncommittedChanges);
        Rows.Clear();
        foreach (var row in rows)
        {
            Rows.Add(row);
        }

        SelectedRow = Rows.FirstOrDefault(row => selectedId is not null && row.Commit?.Id == selectedId) ?? Rows.FirstOrDefault();
    }

    partial void OnSelectedRowChanged(HistoryRowViewModel? value) => UpdateDiff();

    partial void OnSelectedChangeChanged(DiffRowViewModel? value) => PendingPreview = PreviewChangeAsync(value);

    /// \brief Shows the card of a clicked change: its printing's picture (none when it cannot be found or loaded).
    private async Task PreviewChangeAsync(DiffRowViewModel? change)
    {
        var version = ++_previewVersion;
        PreviewCardName = change?.CardName;
        PreviewImagePath = null;
        if (change?.PreviewPrintingId is not { } printingId || !Guid.TryParse(change.OracleId, out var oracleId))
        {
            return;
        }

        var path = await ImageOfAsync(await _printings.GetPrintingsForCardAsync(oracleId), printingId);
        if (version == _previewVersion)
        {
            PreviewImagePath = path;
        }
    }

    partial void OnCompareWithWorkingCopyChanged(bool value) => UpdateDiff();

    /// \brief Closes the picture of the clicked change.
    [RelayCommand]
    private void ClosePreview() => SelectedChange = null;

    [RelayCommand]
    private async Task RestoreToWorkingCopyAsync(HistoryRowViewModel? row)
    {
        if (row?.Commit is null)
        {
            return;
        }

        await _session.RestoreCommitAsync(row.Commit.Id);
        await RefreshAsync();
    }

    [RelayCommand]
    private async Task HardResetAsync(HistoryRowViewModel? row)
    {
        if (row?.Commit is null)
        {
            return;
        }

        var newer = Rows.TakeWhile(candidate => candidate != row).Count(candidate => !candidate.IsUncommitted);
        var warning = $"Reset '{BranchName}' to \"{row.Message}\"? The {newer} newer commit{(newer == 1 ? string.Empty : "s")} and every uncommitted change will be lost.";
        if (!_dialogs.Confirm($"Reset '{BranchName}' (hard)", warning))
        {
            return;
        }

        await _session.HardResetAsync(row.Commit.Id);
        await RefreshAsync();
    }

    /// \brief Every commit but the initial one can be deleted.
    private static bool CanDeleteCommit(HistoryRowViewModel? row) => row?.Commit?.ParentId is not null;

    /// \brief Asks first, then deletes a commit that is not worth keeping; the deck itself does not change.
    [RelayCommand(CanExecute = nameof(CanDeleteCommit))]
    private async Task DeleteCommitAsync(HistoryRowViewModel? row)
    {
        if (!CanDeleteCommit(row)
            || !_dialogs.Confirm("Delete commit", $"Delete the commit \"{row!.Message}\"? Its changes stay in the deck and are shown with the next commit."))
        {
            return;
        }

        await _session.DeleteCommitAsync(row.Commit!.Id);
        await RefreshAsync();
    }

    /// \brief Whether a change has a state to go back to. The parameter is not typed: the refresh removes the clicked
    /// button, whose parameter becomes {DisconnectedItem} (a typed command would throw).
    private static bool CanRestoreCard(object? change) => change is DiffRowViewModel { RestoreSourceId: not null };

    /// \brief Puts the card of a change back to the row's restore source.
    /// \param change The change (DiffRowViewModel); anything else is ignored.
    [RelayCommand(CanExecute = nameof(CanRestoreCard))]
    private async Task RestoreCardAsync(object? change)
    {
        if (change is not DiffRowViewModel { RestoreSourceId: { } sourceId } row)
        {
            return;
        }

        await _session.RestoreCardAsync(sourceId, row.OracleId);
        await RefreshAsync();
    }

    /// \brief Gives each change the commit its button goes back to: HEAD for the uncommitted row, the compared commit
    /// against the working copy, else what undoes or brings back the commit's own change.
    private void SetRestoreSources(IReadOnlyList<DiffRowViewModel> rows, HistoryRowViewModel? selected, bool withWorkingCopy)
    {
        foreach (var row in rows)
        {
            if (selected?.Commit is not { } commit)
            {
                (row.RestoreSourceId, row.RestoreLabel) = (_session.Head?.Id, "Discard Change");
            }
            else if (withWorkingCopy)
            {
                row.RestoreSourceId = commit.Id;
            }
            else
            {
                var source = _session.RestoreSourceOf(commit, _history, row.OracleId);
                row.RestoreSourceId = source?.Id;
                // Going back before the commit undoes its change, unless the commit had removed the card: then it is restored.
                row.RestoreLabel = source is not null && source.Id != commit.Id && commit.Snapshot.EntriesOf(row.OracleId).Count > 0
                    ? "Undo Change"
                    : "Restore Card";
            }
        }
    }

    private async Task<string?> ImageOfAsync(IReadOnlyList<CardPrinting> printings, string printingId)
    {
        var printing = printings.FirstOrDefault(candidate => candidate.HasId(printingId));
        if (!PrintingImages.TryGetImageUri(printing, out var uri))
        {
            return null;
        }

        try
        {
            return await _images.GetImagePathAsync(printing!.ScryfallId, uri);
        }
        catch (Exception exception) when (PrintingImages.IsMissingPicture(exception))
        {
            return null;
        }
    }

    private void UpdateDiff()
    {
        var diff = Compare(SelectedRow);
        var rows = diff is null ? [] : DiffRowViewModel.Of(diff);
        SetRestoreSources(rows, SelectedRow, CompareWithWorkingCopy);

        SelectedChange = null;
        DiffRows.Clear();
        foreach (var row in rows)
        {
            DiffRows.Add(row);
        }

        HasNoChanges = diff is { IsEmpty: true };
    }

    /// \brief The uncommitted row compares HEAD with the deck; a commit shows its own diff, or the deck against it.
    private DeckDiffResult? Compare(HistoryRowViewModel? row) => row switch
    {
        null => null,
        { Commit: null } => _session.Head is { } head ? _session.DiffWithWorkingCopy(head) : null,
        { Commit: { } commit } when CompareWithWorkingCopy => _session.DiffWithWorkingCopy(commit),
        { Commit: { } commit } => _session.DiffWithParent(commit, _history),
    };
}
