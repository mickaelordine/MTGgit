using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief A section about the whole deck: asked when it is opened, and again when it is opened after the deck changed.
/// \details Cards added while it is being read do not change it, only the next visit does.
public abstract partial class DeckWideSuggestionsViewModel : CardSuggestionsViewModel
{
    private Guid? _deckId;
    private string? _shownFor;

    /// \brief Creates the section.
    /// \param session The open-deck session.
    /// \param printings The printing catalog, used to pick the printing of an added card.
    protected DeckWideSuggestionsViewModel(DeckSession session, IPrintingService printings)
        : base(session, printings)
    {
        Session.Changed += (_, _) => ForgetAnotherDeck();
    }

    /// \brief Gets the search started by the latest visit or filter (completed when idle).
    public Task Update { get; protected set; } = Task.CompletedTask;

    /// \brief The section is opened: asks, unless what is shown is still about this Mainboard.
    public void Open()
    {
        if (Session.Deck is { } deck && _shownFor != KeyOf(deck))
        {
            Update = RefreshAsync();
        }
    }

    /// \brief Asks about the deck and shows the answer.
    /// \param deck The open deck.
    /// \return Whether the answer came and is shown.
    protected abstract Task<bool> AskAsync(Deck deck);

    /// \brief Empties the section because another deck was opened.
    protected virtual void Forget() => Clear();

    /// \brief What the answer depends on: the Commanders and the Mainboard.
    protected virtual string KeyOf(Deck deck)
    {
        ArgumentNullException.ThrowIfNull(deck);
        return string.Join('\n', deck.Commanders.Select(commander => commander.Name)
            .Concat(deck.Entries.Where(entry => entry.Zone == DeckZone.Mainboard).Select(entry => $"{entry.Quantity} {entry.OracleId}").Order(StringComparer.Ordinal)));
    }

    /// \brief Asks again for the deck as it is now.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task RefreshAsync()
    {
        BeforeRefresh();
        return AskAgainAsync();
    }

    /// \brief Called before a new question, not when more of the same answer is asked.
    protected virtual void BeforeRefresh()
    {
    }

    /// \brief Asks for the deck as it is now and remembers what it was asked for.
    protected async Task AskAgainAsync()
    {
        if (Session.Deck is not { } deck)
        {
            return;
        }

        var key = KeyOf(deck);
        _shownFor = key;
        if (!await AskAsync(deck) && _shownFor == key && !IsSearching)
        {
            _shownFor = null; // failed: tried again at the next visit
        }
    }

    private void ForgetAnotherDeck()
    {
        if (Session.DeckId != _deckId)
        {
            _deckId = Session.DeckId;
            _shownFor = null;
            Forget();
        }
    }
}
