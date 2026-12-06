using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.UI;

/// \brief Holds the deck currently open in the editor and keeps the identity theme in step with its Commanders.
/// \details Every view model reads the deck from here and listens to Changed, so a change made in one panel
///          (a new Commander, an added card) is visible in all the others.
public sealed class DeckSession
{
    private readonly IColorIdentityThemeService _theme;

    /// \brief Creates a session with no open deck and applies the Colorless theme.
    /// \param theme The identity theme service.
    public DeckSession(IColorIdentityThemeService theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        _theme = theme;
        _theme.Apply(EffectiveColorIdentity);
    }

    /// \brief Raised after the open deck or any of its content changed.
    public event EventHandler? Changed;

    /// \brief Gets the open deck, or null before a Commander is chosen.
    public Deck? Deck { get; private set; }

    /// \brief Gets the effective identity of the open deck; Colorless when no deck is open.
    public ColorIdentity EffectiveColorIdentity => Deck?.EffectiveColorIdentity ?? ColorIdentity.Parse(string.Empty);

    /// \brief Gets the catalog card of the primary Commander (type line and rules text included).
    public CardSearchResult? PrimaryCommanderCard { get; private set; }

    /// \brief Gets the catalog card of the secondary Commander, if any.
    public CardSearchResult? SecondaryCommanderCard { get; private set; }

    /// \brief Gets whether the primary Commander allows a second one (Partner, Background, Doctor...).
    public bool CanHaveSecondCommander =>
        PrimaryCommanderCard is not null && CommanderPairing.AllowsSecondCommander(PrimaryCommanderCard);

    /// \brief Determines whether a card can join the primary Commander as second Commander.
    /// \param candidate The candidate card.
    /// \return True when the pair is legal.
    public bool IsValidSecondCommander(CardSearchResult candidate) =>
        PrimaryCommanderCard is not null && CommanderPairing.SecondaryMechanic(PrimaryCommanderCard, candidate) is not null;

    /// \brief Sets the primary Commander: starts a new deck when none is open, otherwise replaces it and keeps the cards.
    ///        A second Commander that cannot pair with the new primary is removed.
    /// \param commander The Commander picked from the catalog.
    public void SelectPrimaryCommander(CardSearchResult commander)
    {
        ArgumentNullException.ThrowIfNull(commander);
        var deckCommander = ToDeckCommander(commander, DeckCommanderMechanic.Primary);
        if (Deck is null)
        {
            Deck = Deck.Create(deckCommander);
        }
        else
        {
            Deck.ChangePrimaryCommander(deckCommander);
        }

        PrimaryCommanderCard = commander;
        if (SecondaryCommanderCard is not null && !IsValidSecondCommander(SecondaryCommanderCard))
        {
            Deck.ChangeSecondaryCommander(null);
            SecondaryCommanderCard = null;
        }

        ApplyThemeAndNotify();
    }

    /// \brief Sets the second Commander of the open deck.
    /// \param commander A card that pairs with the primary Commander.
    public void SelectSecondaryCommander(CardSearchResult commander)
    {
        ArgumentNullException.ThrowIfNull(commander);
        var primary = PrimaryCommanderCard ?? throw new InvalidOperationException("Choose the primary Commander first.");
        var mechanic = CommanderPairing.SecondaryMechanic(primary, commander)
            ?? throw new InvalidOperationException($"{commander.Name} cannot pair with {primary.Name}.");

        Deck!.ChangeSecondaryCommander(ToDeckCommander(commander, mechanic));
        SecondaryCommanderCard = commander;
        ApplyThemeAndNotify();
    }

    /// \brief Removes the second Commander; the identity falls back to the primary one.
    public void RemoveSecondaryCommander()
    {
        if (Deck is null || SecondaryCommanderCard is null)
        {
            return;
        }

        Deck.ChangeSecondaryCommander(null);
        SecondaryCommanderCard = null;
        ApplyThemeAndNotify();
    }

    /// \brief Adds one copy of a card, in the given printing, to the Mainboard of the open deck.
    /// \param card The catalog card.
    /// \param printing The printing to add (usually the latest).
    public void AddToMainboard(CardSearchResult card, CardPrinting printing)
    {
        ArgumentNullException.ThrowIfNull(card);
        ArgumentNullException.ThrowIfNull(printing);
        Edit(deck => deck.AddCard(
            card.OracleId,
            printing.ScryfallId.ToString("D"),
            DeckZone.Mainboard,
            oracleCard: ToOracleCard(card)));
    }

    /// \brief Applies a change to the open deck and notifies every view.
    /// \param change The deck operation (move, quantity, printing, tag...).
    public void Edit(Action<Deck> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        change(Deck ?? throw new InvalidOperationException("Choose a Commander first."));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static DeckCommander ToDeckCommander(CardSearchResult card, DeckCommanderMechanic mechanic) =>
        new(card.Name, IdentityOf(card), mechanic);

    private static OracleCard ToOracleCard(CardSearchResult card) =>
        new(card.Name, card.TypeLine, IdentityOf(card));

    private static ColorIdentity IdentityOf(CardSearchResult card) => ColorIdentity.Parse(card.ColorIdentity);

    private void ApplyThemeAndNotify()
    {
        _theme.Apply(EffectiveColorIdentity);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
