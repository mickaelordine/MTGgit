using System.Collections.ObjectModel;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief One branch of the list.
/// \param Branch The branch.
public sealed record BranchRow(DeckBranch Branch)
{
    /// \brief Gets the branch name.
    public string Name => Branch.Name;

    /// \brief Gets whether the deck is on this branch.
    public bool IsCurrent => Branch.IsCurrent;

    /// \brief Gets the last commit and what is pending, in words.
    public string Summary => string.Join(" · ", new[]
    {
        Branch.Head.Message,
        Branch.UnmergedCommits == 0 ? null : $"{Branch.UnmergedCommits} to merge",
        Branch.HasUncommittedChanges ? "uncommitted changes" : null,
    }.OfType<string>());
}

/// \brief The Branches dialog: variants of the open deck to create, switch to, compare, merge and delete.
public sealed partial class BranchesViewModel : ObservableObject
{
    private readonly DeckSession _session;
    private readonly IDialogService _dialogs;

    /// \brief Creates the view model.
    /// \param session The open deck.
    /// \param dialogs Asks names, confirmations and merge choices.
    public BranchesViewModel(DeckSession session, IDialogService dialogs)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(dialogs);
        _session = session;
        _dialogs = dialogs;
    }

    /// \brief Gets the branches, main first.
    public ObservableCollection<BranchRow> Branches { get; } = [];

    /// \brief Gets what changes going from the open deck to the selected branch.
    public ObservableCollection<DiffRowViewModel> DiffRows { get; } = [];

    /// \brief Gets or sets the selected branch.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CompareText), nameof(MergeText))]
    [NotifyCanExecuteChangedFor(nameof(SwitchCommand), nameof(MergeCommand), nameof(DeleteCommand))]
    private BranchRow? _selectedBranch;

    /// \brief Gets why the last action was refused, or null.
    [ObservableProperty]
    private string? _error;

    /// \brief Gets the outcome of the last action, or null.
    [ObservableProperty]
    private string? _status;

    /// \brief Gets what the list of changes compares.
    public string CompareText => SelectedBranch switch
    {
        null => string.Empty,
        { IsCurrent: true } => "You are on this branch. Select another one to compare it.",
        { } other when DiffRows.Count == 0 => $"The last commit of \"{other.Name}\" is the same as your deck.",
        { } other => $"From your deck (\"{_session.CurrentBranch}\") to the last commit of \"{other.Name}\":",
    };

    /// \brief Gets the label of the merge button.
    public string MergeText => $"Merge into \"{_session.CurrentBranch}\"";

    /// \brief Reloads the branches and selects one (the one selected before, or the current one).
    /// \param select The branch to select, or null.
    public async Task RefreshAsync(string? select = null)
    {
        select ??= SelectedBranch?.Name;
        var branches = await _session.ListBranchesAsync();
        SelectedBranch = null;
        Branches.Clear();
        foreach (var branch in branches)
        {
            Branches.Add(new BranchRow(branch));
        }

        SelectedBranch = Branches.FirstOrDefault(row => row.Name == select) ?? Branches.FirstOrDefault(row => row.IsCurrent);
    }

    partial void OnSelectedBranchChanging(BranchRow? value)
    {
        DiffRows.Clear();
        if (value is { IsCurrent: false })
        {
            foreach (var row in DiffRowViewModel.Of(_session.CompareWithBranch(value.Branch)))
            {
                DiffRows.Add(row);
            }
        }
    }

    /// \brief Asks a name and creates a branch from the deck as it is; the deck moves onto it.
    [RelayCommand]
    private Task CreateAsync() => TryAsync(async () =>
    {
        if (_dialogs.AskText("New branch", string.Empty) is not { } name)
        {
            return null;
        }

        await _session.CreateBranchAsync(name);
        await RefreshAsync(_session.CurrentBranch);
        return $"Now on the new branch \"{_session.CurrentBranch}\".";
    });

    private bool IsAnotherBranch() => SelectedBranch is { IsCurrent: false };

    private bool CanMerge() => SelectedBranch is { IsCurrent: false, Branch.UnmergedCommits: > 0 };

    private bool CanDelete() => IsAnotherBranch() && SelectedBranch!.Name != DeckVersionControlService.MainBranch;

    /// \brief Moves the deck onto the selected branch; the uncommitted changes wait on the branch left.
    [RelayCommand(CanExecute = nameof(IsAnotherBranch))]
    private Task SwitchAsync() => TryAsync(async () =>
    {
        var name = SelectedBranch!.Name;
        await _session.SwitchBranchAsync(name);
        await RefreshAsync(name);
        return $"Now on \"{name}\".";
    });

    /// \brief Merges the selected branch into the current one; cards changed on both are chosen first.
    [RelayCommand(CanExecute = nameof(CanMerge))]
    private Task MergeAsync() => TryAsync(async () =>
    {
        var name = SelectedBranch!.Name;
        var merge = await _session.PlanMergeAsync(name);
        var choices = new MergeViewModel(_session.CurrentBranch!, name, merge.Conflicts);
        if (merge.Conflicts.Count > 0 && !_dialogs.ShowMerge(choices))
        {
            return null;
        }

        await _session.MergeBranchAsync(name, choices.TakenFromOther);
        await RefreshAsync(name);
        return $"\"{name}\" merged into \"{_session.CurrentBranch}\".";
    });

    /// \brief Asks first, then deletes the selected branch.
    [RelayCommand(CanExecute = nameof(CanDelete))]
    private Task DeleteAsync() => TryAsync(async () =>
    {
        var branch = SelectedBranch!.Branch;
        var lost = new[]
        {
            branch.UnmergedCommits == 0 ? null : $"{branch.UnmergedCommits} commit{(branch.UnmergedCommits == 1 ? string.Empty : "s")} not in \"{_session.CurrentBranch}\"",
            branch.HasUncommittedChanges ? "uncommitted changes" : null,
        }.OfType<string>().ToArray();
        var warning = lost.Length == 0 ? "Nothing is lost: its commits are all in the current branch." : $"It has {string.Join(" and ", lost)}.";
        if (!_dialogs.Confirm("Delete branch", $"Delete the branch \"{branch.Name}\"? {warning}"))
        {
            return null;
        }

        await _session.DeleteBranchAsync(branch.Name);
        await RefreshAsync(_session.CurrentBranch);
        return $"\"{branch.Name}\" deleted.";
    });

    /// \brief Runs an action giving its outcome (null: nothing to say); a failure is shown, never thrown.
    private async Task TryAsync(Func<Task<string?>> action)
    {
        Error = null;
        Status = null;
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

/// \brief One card to choose in a merge.
public sealed partial class MergeChoice : ObservableObject
{
    internal MergeChoice(MergeConflict conflict, string current, string other)
    {
        OracleId = conflict.OracleId;
        CardName = conflict.CardName;
        OursText = $"{current}: {Describe(conflict.Ours)}";
        TheirsText = $"{other}: {Describe(conflict.Theirs)}";
    }

    /// \brief Gets the card.
    public string OracleId { get; }

    /// \brief Gets the card name.
    public string CardName { get; }

    /// \brief Gets how the card is on the current branch.
    public string OursText { get; }

    /// \brief Gets how the card is on the merged branch.
    public string TheirsText { get; }

    /// \brief Gets or sets whether the card is taken from the merged branch (it stays as it is otherwise).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KeepOurs))]
    private bool _takeTheirs;

    /// \brief Gets or sets whether the card stays as it is on the current branch.
    public bool KeepOurs
    {
        get => !TakeTheirs;
        set => TakeTheirs = !value;
    }

    private static string Describe(IReadOnlyList<SnapshotEntry> entries) => entries.Count == 0
        ? "not in the deck"
        : string.Join(", ", entries.Select(entry => string.Join(' ', entry.Tags.Prepend($"{entry.Quantity} in {entry.Zone}"))));
}

/// \brief The Merge dialog: the cards changed on both branches, to choose one by one.
public sealed class MergeViewModel
{
    /// \brief Creates the view model; every card starts as it is on the current branch.
    /// \param current The current branch.
    /// \param other The branch being merged.
    /// \param conflicts The cards to choose.
    public MergeViewModel(string current, string other, IReadOnlyList<MergeConflict> conflicts)
    {
        ArgumentNullException.ThrowIfNull(conflicts);
        Title = $"Merge \"{other}\" into \"{current}\"";
        Choices = conflicts.Select(conflict => new MergeChoice(conflict, current, other)).ToArray();
    }

    /// \brief Gets the dialog title.
    public string Title { get; }

    /// \brief Gets the cards to choose.
    public IReadOnlyList<MergeChoice> Choices { get; }

    /// \brief Gets the cards to take from the merged branch.
    public IReadOnlyList<string> TakenFromOther => Choices.Where(choice => choice.TakeTheirs).Select(choice => choice.OracleId).ToArray();
}
