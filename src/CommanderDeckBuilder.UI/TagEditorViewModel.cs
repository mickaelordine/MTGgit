using System.Collections.ObjectModel;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The "Add Tag" popup of a deck entry: its #tags, the recent tags, adding/removing tags, and suggestions.
public sealed partial class TagEditorViewModel : ObservableObject
{
    private readonly DeckSession _session;
    private readonly ITagSuggestionService _suggestions;
    private readonly ITagUsageStore _usages;
    private readonly TimeProvider _time;

    /// \brief Creates the tag editor.
    /// \param session The open-deck session.
    /// \param suggestions The tag suggestion service.
    /// \param usages Where tag uses are recorded (recent tags).
    /// \param time The clock stamping tag uses.
    public TagEditorViewModel(DeckSession session, ITagSuggestionService suggestions, ITagUsageStore usages, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(suggestions);
        ArgumentNullException.ThrowIfNull(usages);
        ArgumentNullException.ThrowIfNull(time);
        _session = session;
        _suggestions = suggestions;
        _usages = usages;
        _time = time;
        _session.Changed += (_, _) => Refresh();
    }

    /// \brief Gets the entry being edited, or null when no card is selected.
    [ObservableProperty]
    private DeckCardEntry? _selectedEntry;

    /// \brief Gets whether the popup is open.
    [ObservableProperty]
    private bool _isOpen;

    /// \brief Gets or sets the tag being typed (e.g. "#Ramp" or "#!Staple").
    [ObservableProperty]
    private string _newTag = string.Empty;

    /// \brief Gets the reason the last tag was rejected or not recorded, or null.
    [ObservableProperty]
    private string? _errorMessage;

    /// \brief Gets the tags of the selected entry.
    public ObservableCollection<string> Tags { get; } = [];

    /// \brief Gets the existing tags that match the text being typed.
    public ObservableCollection<string> Suggestions { get; } = [];

    /// \brief Gets the most recently used tags (global ones of every deck, local ones of this deck), newest first.
    public ObservableCollection<string> RecentTags { get; } = [];

    partial void OnNewTagChanged(string value)
    {
        Suggestions.Clear();
        if (_session.Deck is not { } deck)
        {
            return;
        }

        // Only the open deck is in memory, so it is also the source of global tags (recent tags cover the others).
        foreach (var suggestion in _suggestions.GetSuggestions(deck, [deck], value))
        {
            Suggestions.Add(suggestion);
        }
    }

    [RelayCommand]
    private async Task OpenAsync(DeckCardEntry? entry)
    {
        if (entry is null)
        {
            return;
        }

        SelectedEntry = entry;
        NewTag = string.Empty;
        ErrorMessage = null;
        Refresh();
        IsOpen = true;
        await LoadRecentTagsAsync();
    }

    [RelayCommand]
    private void Close() => IsOpen = false;

    [RelayCommand]
    private async Task AddTagAsync()
    {
        if (SelectedEntry is not { } entry || _session.DeckId is not { } deckId || string.IsNullOrWhiteSpace(NewTag))
        {
            return;
        }

        if (!Tag.TryParse(NewTag, out var tag, out var error))
        {
            ErrorMessage = error;
            return;
        }

        var usage = new TagUsage(tag.Value, deckId, _time.GetUtcNow());
        ErrorMessage = null;
        NewTag = string.Empty;
        _session.Edit(deck => deck.AddTag(entry.SelectedPrintingScryfallId, usage.Tag, entry.Zone));
        try
        {
            await _usages.RecordAsync(usage);
        }
        catch (Exception exception)
        {
            ErrorMessage = $"Recent tags could not be saved: {exception.Message}";
            return;
        }

        await LoadRecentTagsAsync();
    }

    /// \brief Adds an existing tag (a suggestion or a recent tag) with one click.
    [RelayCommand]
    private Task PickTagAsync(string? tag)
    {
        if (tag is null)
        {
            return Task.CompletedTask;
        }

        NewTag = tag;
        return AddTagAsync();
    }

    [RelayCommand]
    private void RemoveTag(string? tag)
    {
        if (SelectedEntry is { } entry && tag is not null)
        {
            _session.Edit(deck => deck.RemoveTag(entry.SelectedPrintingScryfallId, tag, entry.Zone));
        }
    }

    private async Task LoadRecentTagsAsync()
    {
        if (_session.DeckId is not { } deckId)
        {
            return;
        }

        RecentTags.Clear();
        IReadOnlyList<TagUsage> usages;
        try
        {
            usages = await _usages.ListAsync();
        }
        catch (Exception exception)
        {
            ErrorMessage = $"Recent tags could not be read: {exception.Message}";
            return;
        }

        foreach (var tag in Core.RecentTags.For(usages, deckId))
        {
            RecentTags.Add(tag);
        }
    }

    private void Refresh()
    {
        if (SelectedEntry is not null && _session.Deck?.Entries.Contains(SelectedEntry) != true)
        {
            SelectedEntry = null;
            IsOpen = false;
        }

        Tags.Clear();
        foreach (var tag in SelectedEntry?.Tags ?? [])
        {
            Tags.Add(tag);
        }
    }
}
