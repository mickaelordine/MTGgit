using System.Collections.ObjectModel;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The tag editor of the selected deck entry: its #tags, adding/removing tags, and suggestions.
public sealed partial class TagEditorViewModel : ObservableObject
{
    private readonly DeckSession _session;
    private readonly ITagSuggestionService _suggestions;

    /// \brief Creates the tag editor.
    /// \param session The open-deck session.
    /// \param suggestions The tag suggestion service.
    public TagEditorViewModel(DeckSession session, ITagSuggestionService suggestions)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(suggestions);
        _session = session;
        _suggestions = suggestions;
        _session.Changed += (_, _) => Refresh();
    }

    /// \brief Gets the entry being edited, or null when no card is selected.
    [ObservableProperty]
    private DeckCardEntry? _selectedEntry;

    /// \brief Gets or sets the tag being typed (e.g. "#Ramp" or "#!Staple").
    [ObservableProperty]
    private string _newTag = string.Empty;

    /// \brief Gets the reason the last tag was rejected, or null.
    [ObservableProperty]
    private string? _errorMessage;

    /// \brief Gets the tags of the selected entry.
    public ObservableCollection<string> Tags { get; } = [];

    /// \brief Gets the existing tags that match the text being typed.
    public ObservableCollection<string> Suggestions { get; } = [];

    partial void OnNewTagChanged(string value)
    {
        Suggestions.Clear();
        if (_session.Deck is not { } deck)
        {
            return;
        }

        // Only one deck is open (no deck library yet), so it is also the source of global tags.
        foreach (var suggestion in _suggestions.GetSuggestions(deck, [deck], value))
        {
            Suggestions.Add(suggestion);
        }
    }

    [RelayCommand]
    private void Select(DeckCardEntry? entry)
    {
        SelectedEntry = entry;
        ErrorMessage = null;
        Refresh();
    }

    [RelayCommand]
    private void AddTag()
    {
        if (SelectedEntry is not { } entry || string.IsNullOrWhiteSpace(NewTag))
        {
            return;
        }

        if (!Tag.TryParse(NewTag, out _, out var error))
        {
            ErrorMessage = error;
            return;
        }

        var tag = NewTag;
        ErrorMessage = null;
        NewTag = string.Empty;
        _session.Edit(deck => deck.AddTag(entry.SelectedPrintingScryfallId, tag));
    }

    [RelayCommand]
    private void UseSuggestion(string? tag)
    {
        if (tag is null)
        {
            return;
        }

        NewTag = tag;
        AddTag();
    }

    [RelayCommand]
    private void RemoveTag(string? tag)
    {
        if (SelectedEntry is { } entry && tag is not null)
        {
            _session.Edit(deck => deck.RemoveTag(entry.SelectedPrintingScryfallId, tag));
        }
    }

    private void Refresh()
    {
        if (SelectedEntry is not null && _session.Deck?.Entries.Contains(SelectedEntry) != true)
        {
            SelectedEntry = null;
        }

        Tags.Clear();
        foreach (var tag in SelectedEntry?.Tags ?? [])
        {
            Tags.Add(tag);
        }
    }
}
