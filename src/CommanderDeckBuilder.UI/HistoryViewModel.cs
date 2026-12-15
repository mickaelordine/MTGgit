using System.Collections.ObjectModel;
using System.Globalization;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief How a diff row changes the deck: drives the sign and its color.
public enum DiffSign
{
    /// \brief A card or copies added (green +).
    Added,

    /// \brief A card or copies removed (red −).
    Removed,

    /// \brief A zone move, printing switch or tag change (amber ~).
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

    /// \brief Gets whether this row is the HEAD of main (the [main] badge).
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
public sealed partial class DiffRowViewModel : ObservableObject
{
    internal DiffRowViewModel(DiffSign sign, string text, DiffCard card, string? oldPrintingId = null, string? newPrintingId = null)
    {
        Sign = sign;
        Text = text;
        OracleId = card.OracleId;
        CardName = card.Name;
        OldPrintingId = oldPrintingId;
        NewPrintingId = newPrintingId;
        PreviewPrintingId = newPrintingId ?? card.PrintingId;
    }

    /// \brief Gets the name of the card the row is about.
    public string CardName { get; }

    /// \brief Gets the printing shown when the row is clicked (the new one of a printing switch), or null.
    public string? PreviewPrintingId { get; }

    /// \brief Gets the kind of change.
    public DiffSign Sign { get; }

    /// \brief Gets the sign shown in front of the row (+, −, ~).
    public string Symbol => Sign switch
    {
        DiffSign.Added => "+",
        DiffSign.Removed => "−",
        _ => "~",
    };

    /// \brief Gets the description ("Sol Ring ×1 (Mainboard)", "Sol Ring: [LEA] → [CMM]").
    public string Text { get; }

    /// \brief Gets the card the row is about (used by Restore Card).
    public string OracleId { get; }

    /// \brief Gets the commit the row's button takes the card back to, or null when there is nothing to restore.
    public string? RestoreSourceId { get; internal set; }

    /// \brief Gets the label of the row's button: "Discard Change", "Restore Card" or "Undo Change".
    public string RestoreLabel { get; internal set; } = "Restore Card";

    /// \brief Gets the printing before a printing switch, else null.
    public string? OldPrintingId { get; }

    /// \brief Gets the printing after a printing switch, else null.
    public string? NewPrintingId { get; }

    /// \brief Gets whether the row is a printing switch (hover shows both images).
    public bool IsPrintingChange => OldPrintingId is not null && NewPrintingId is not null;

    /// \brief Gets the cached image of the old printing, once hovered.
    [ObservableProperty]
    private string? _oldImagePath;

    /// \brief Gets the cached image of the new printing, once hovered.
    [ObservableProperty]
    private string? _newImagePath;
}

/// \brief The History window: SourceTree-style commit list, diff inspector and rollbacks of the open deck (#10).
public sealed partial class HistoryViewModel : ObservableObject
{
    private readonly DeckSession _session;
    private readonly IPrintingService _printings;
    private readonly IImageCacheService _images;
    private readonly IDialogService _dialogs;
    private long _diffVersion;
    private long _previewVersion;
    private IReadOnlyList<DeckCommit> _history = [];

    /// \brief Creates the History view model.
    /// \param session The open deck and its history.
    /// \param printings The printing catalog (set codes and images of printing switches).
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

    /// \brief Gets the diff being computed after the last selection or mode change.
    public Task PendingDiff { get; private set; } = Task.CompletedTask;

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
        await PendingDiff;
    }

    partial void OnSelectedRowChanged(HistoryRowViewModel? value) => PendingDiff = UpdateDiffAsync();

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

    partial void OnCompareWithWorkingCopyChanged(bool value) => PendingDiff = UpdateDiffAsync();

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
        var warning = $"Reset 'main' to \"{row.Message}\"? The {newer} newer commit{(newer == 1 ? string.Empty : "s")} and every uncommitted change will be lost.";
        if (!_dialogs.Confirm("Reset 'main' (hard)", warning))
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

    /// \brief Loads the old and new images of a hovered printing switch; a missing picture leaves them empty.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task PreviewPrintingsAsync(DiffRowViewModel? change)
    {
        if (change is not { IsPrintingChange: true } || !Guid.TryParse(change.OracleId, out var oracleId))
        {
            return;
        }

        var printings = await _printings.GetPrintingsForCardAsync(oracleId);
        change.OldImagePath = await ImageOfAsync(printings, change.OldPrintingId!);
        change.NewImagePath = await ImageOfAsync(printings, change.NewPrintingId!);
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

    private async Task UpdateDiffAsync()
    {
        var version = ++_diffVersion;
        var selected = SelectedRow;
        var diff = Compare(selected);
        var rows = diff is null ? [] : await ToRowsAsync(diff);
        if (version != _diffVersion)
        {
            return;
        }

        SetRestoreSources(rows, selected, CompareWithWorkingCopy);

        SelectedChange = null;
        DiffRows.Clear();
        foreach (var row in rows)
        {
            DiffRows.Add(row);
        }
    }

    /// \brief The uncommitted row compares HEAD with the deck; a commit shows its own diff, or the deck against it.
    private DeckDiffResult? Compare(HistoryRowViewModel? row) => row switch
    {
        null => null,
        { Commit: null } => _session.Head is { } head ? _session.DiffWithWorkingCopy(head) : null,
        { Commit: { } commit } when CompareWithWorkingCopy => _session.DiffWithWorkingCopy(commit),
        { Commit: { } commit } => _session.DiffWithParent(commit, _history),
    };

    private async Task<IReadOnlyList<DiffRowViewModel>> ToRowsAsync(DeckDiffResult diff)
    {
        var rows = new List<DiffRowViewModel>();
        rows.AddRange(diff.AddedCards.Select(change =>
            new DiffRowViewModel(DiffSign.Added, $"{change.Card.Name} ×{change.Quantity} ({change.Zone})", change.Card)));
        rows.AddRange(diff.RemovedCards.Select(change =>
            new DiffRowViewModel(DiffSign.Removed, $"{change.Card.Name} ×{change.Quantity} ({change.Zone})", change.Card)));
        rows.AddRange(diff.QuantityChangedCards.Select(change => new DiffRowViewModel(
            change.NewQuantity > change.OldQuantity ? DiffSign.Added : DiffSign.Removed,
            $"{change.Card.Name} {change.OldQuantity} → {change.NewQuantity} ({change.Zone})",
            change.Card)));
        rows.AddRange(diff.ZoneMovedCards.Select(change =>
            new DiffRowViewModel(DiffSign.Changed, $"{change.Card.Name}: {change.FromZone} → {change.ToZone}", change.Card)));
        foreach (var change in diff.PrintingChangedCards)
        {
            var setCodes = await SetCodesAsync(change.Card.OracleId);
            rows.Add(new DiffRowViewModel(
                DiffSign.Changed,
                $"{change.Card.Name}: [{SetOf(setCodes, change.OldPrintingId)}] → [{SetOf(setCodes, change.NewPrintingId)}]",
                change.Card,
                change.OldPrintingId,
                change.NewPrintingId));
        }

        rows.AddRange(diff.TagsChangedCards.Select(change => new DiffRowViewModel(
            DiffSign.Changed,
            $"{change.Card.Name}: {string.Join(' ', change.AddedTags.Select(tag => "+" + tag).Concat(change.RemovedTags.Select(tag => "−" + tag)))}",
            change.Card)));
        return rows;
    }

    private async Task<IReadOnlyList<CardPrinting>> SetCodesAsync(string oracleId) =>
        Guid.TryParse(oracleId, out var id)
            ? await _printings.GetPrintingsForCardAsync(id)
            : [];

    private static string SetOf(IReadOnlyList<CardPrinting> printings, string printingId) =>
        printings.FirstOrDefault(printing => printing.HasId(printingId))?.SetCode.ToUpperInvariant() ?? "?";
}
