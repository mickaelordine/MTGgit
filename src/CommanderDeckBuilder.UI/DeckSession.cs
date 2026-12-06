using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.UI;

/// \brief Holds the deck currently open in the editor and keeps the identity theme in step with its Commanders.
/// \details Every view model reads the deck from here and listens to Changed, so a change made in one panel
///          (a new Commander, an added card) is visible in all the others.
public sealed class DeckSession
{
    private readonly IColorIdentityThemeService _theme;
    private readonly IDeckRepository _decks;
    private readonly IPrintingService _printings;
    private readonly SemaphoreSlim _saveLock = new(1, 1);

    /// \brief Creates a session with no open deck and applies the Colorless theme.
    /// \param theme The identity theme service.
    /// \param decks The deck library every change is saved to.
    /// \param printings The printing catalog (a new deck lists its Commanders with their newest printing).
    public DeckSession(IColorIdentityThemeService theme, IDeckRepository decks, IPrintingService printings)
    {
        ArgumentNullException.ThrowIfNull(theme);
        ArgumentNullException.ThrowIfNull(decks);
        ArgumentNullException.ThrowIfNull(printings);
        _theme = theme;
        _decks = decks;
        _printings = printings;
        _theme.Apply(EffectiveColorIdentity);
    }

    /// \brief Raised after the open deck or any of its content changed.
    public event EventHandler? Changed;

    /// \brief Raised when a save fails or succeeds again (SaveError changed).
    public event EventHandler? SaveErrorChanged;

    /// \brief Gets the open deck, or null before a Commander is chosen.
    public Deck? Deck { get; private set; }

    /// \brief Gets the library identifier of the open deck.
    public Guid? DeckId { get; private set; }

    /// \brief Gets the display name of the open deck.
    public string? DeckName { get; private set; }

    /// \brief Gets the save started by the last change (completed when nothing is being saved).
    public Task PendingSave { get; private set; } = Task.CompletedTask;

    /// \brief Gets why the last save failed, or null when the deck is saved.
    public string? SaveError { get; private set; }

    /// \brief Gets the effective identity of the open deck; Colorless when no deck is open.
    public ColorIdentity EffectiveColorIdentity => Deck?.EffectiveColorIdentity ?? ColorIdentity.Parse(string.Empty);

    /// \brief Starts a new deck led by the chosen Commander(s); it is saved right away.
    /// \details Each Commander is also a card of the deck (Commander zone) in its newest printing;
    ///          a Commander without any known printing leads the deck without being listed.
    /// \param name The deck name (trimmed).
    /// \param primary The primary Commander.
    /// \param secondary The second Commander, which must pair with the primary one.
    public async Task CreateDeckAsync(string name, CardSearchResult primary, CardSearchResult? secondary)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var deck = CommanderPairing.CreateDeck(primary, secondary);
        foreach (var commander in new[] { primary, secondary }.OfType<CardSearchResult>())
        {
            var printings = await _printings.GetPrintingsForCardAsync(Guid.Parse(commander.OracleId));
            if (printings.Count > 0)
            {
                // IPrintingService returns printings newest first.
                deck.AddCard(commander.OracleId, printings[0].ScryfallId.ToString("D"), DeckZone.Commander, oracleCard: ToOracleCard(commander));
            }
        }

        deck.MarkAsClean();
        SetOpenDeck(deck, Guid.NewGuid(), name.Trim());
        PendingSave = SaveAsync(DeckId!.Value, DeckName!, Deck!);
    }

    /// \brief Opens a deck of the library (nothing is saved: opening is not a change).
    /// \param saved The deck loaded from the library.
    public void Open(SavedDeck saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        SetOpenDeck(saved.Deck, saved.Id, saved.Name);
    }

    /// \brief Closes the open deck (back to the Home); the theme returns to Colorless.
    public void Close() => SetOpenDeck(null, null, null);

    /// \brief Renames the open deck and saves it; the name is library data, so the deck does not become dirty.
    /// \param name The new name (trimmed).
    public void Rename(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _ = Deck ?? throw new InvalidOperationException("Open a deck first.");
        DeckName = name.Trim();
        NotifyAndSave();
    }

    /// \brief Adds one copy of a card, in the given printing, to the Mainboard of the open deck.
    /// \param card The catalog card.
    /// \param printing The printing to add (usually the latest).
    /// \param count How many copies to add (one change, one save).
    public void AddToMainboard(CardSearchResult card, CardPrinting printing, int count = 1)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(printing);
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        var printingId = printing.ScryfallId.ToString("D");
        Edit(deck =>
        {
            deck.AddCard(card.OracleId, printingId, DeckZone.Mainboard, oracleCard: ToOracleCard(card));
            if (count > 1)
            {
                deck.AddCopies(printingId, count - 1);
            }
        });
    }

    /// \brief Applies a change to the open deck and notifies every view.
    /// \param change The deck operation (move, quantity, printing, tag...).
    public void Edit(Action<Deck> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        change(Deck ?? throw new InvalidOperationException("Open a deck first."));
        NotifyAndSave();
    }

    private static OracleCard ToOracleCard(CardSearchResult card) =>
        new(card.Name, card.TypeLine, IdentityOf(card));

    private static ColorIdentity IdentityOf(CardSearchResult card) => ColorIdentity.Parse(card.ColorIdentity);

    private void SetOpenDeck(Deck? deck, Guid? id, string? name)
    {
        Deck = deck;
        DeckId = id;
        DeckName = name;
        _theme.Apply(EffectiveColorIdentity);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void NotifyAndSave()
    {
        Changed?.Invoke(this, EventArgs.Empty);
        PendingSave = SaveAsync(DeckId!.Value, DeckName!, Deck!);
    }

    /// \brief Saves one change at a time; a failure is reported through SaveError, never thrown.
    private async Task SaveAsync(Guid id, string name, Deck deck)
    {
        await _saveLock.WaitAsync();
        try
        {
            await _decks.SaveAsync(id, name, deck);
            SetSaveError(null);
        }
        catch (Exception exception)
        {
            SetSaveError($"Saving the deck failed: {exception.Message}");
        }
        finally
        {
            _saveLock.Release();
        }
    }

    private void SetSaveError(string? error)
    {
        if (SaveError != error)
        {
            SaveError = error;
            SaveErrorChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
