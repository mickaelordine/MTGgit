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
    private readonly IDeckRepository _decks;
    private readonly TimeProvider _time;
    private IReadOnlyList<string> _knownGlobalTags = [];

    /// \brief Creates the tag editor.
    /// \param session The open-deck session.
    /// \param suggestions The tag suggestion service.
    /// \param usages Where tag uses are recorded (recent tags).
    /// \param decks The deck library (the global tags used in every deck).
    /// \param time The clock stamping tag uses.
    public TagEditorViewModel(DeckSession session, ITagSuggestionService suggestions, ITagUsageStore usages, IDeckRepository decks, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(suggestions);
        ArgumentNullException.ThrowIfNull(usages);
        ArgumentNullException.ThrowIfNull(decks);
        ArgumentNullException.ThrowIfNull(time);
        _decks = decks;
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

    /// \brief Gets every global tag of the library the card does not have yet (one-click choices).
    public ObservableCollection<string> GlobalTags { get; } = [];

    partial void OnNewTagChanged(string value)
    {
        Suggestions.Clear();
        if (_session.Deck is not { } deck)
        {
            return;
        }

        // Only the open deck is in memory; the global tags of the other decks come from the library.
        foreach (var suggestion in _suggestions.GetSuggestions(deck, [deck], value, _knownGlobalTags))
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
        await LoadGlobalTagsAsync();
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
    /// \param parameter The tag; anything else (the {DisconnectedItem} of a removed button) is ignored.
    [RelayCommand]
    private Task PickTagAsync(object? parameter)
    {
        if (parameter is not string tag)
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

    /// \brief Takes a suggested tag (global or recent) out of the suggestions; the cards that carry it keep it.
    /// \param parameter The tag; anything else is ignored: the menu item is removed with its tag, so WPF asks again with
    ///        its {DisconnectedItem} when the command ends (a typed parameter would throw and crash the app).
    [RelayCommand]
    private async Task RemoveSuggestionAsync(object? parameter)
    {
        if (parameter is not string tag)
        {
            return;
        }

        try
        {
            await _usages.HideAsync(tag);
        }
        catch (Exception exception)
        {
            ErrorMessage = $"The tag could not be removed: {exception.Message}";
            return;
        }

        await LoadRecentTagsAsync();
        await LoadGlobalTagsAsync();
        OnNewTagChanged(NewTag);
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

    /// \brief Reads the global tags of every deck and every recorded use.
    /// \details Uses that cannot be read were already reported with the recent tags; the decks' tags still count.
    ///          Hidden tags (taken out with "Remove") are left out.
    private async Task LoadGlobalTagsAsync()
    {
        IReadOnlyList<TagUsage> usages;
        IReadOnlyList<string> hidden;
        try
        {
            usages = await _usages.ListAsync();
            hidden = await _usages.ListHiddenAsync();
        }
        catch (Exception)
        {
            (usages, hidden) = ([], []);
        }

        try
        {
            _knownGlobalTags = Core.GlobalTags.From(usages, await _decks.ListTagsAsync(), hidden);
        }
        catch (Exception exception)
        {
            _knownGlobalTags = Core.GlobalTags.From(usages, [], hidden);
            ErrorMessage = $"Global tags could not be read: {exception.Message}";
        }

        Refresh();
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

        GlobalTags.Clear();
        foreach (var tag in _knownGlobalTags.Except(Tags, StringComparer.Ordinal))
        {
            GlobalTags.Add(tag);
        }
    }
}
