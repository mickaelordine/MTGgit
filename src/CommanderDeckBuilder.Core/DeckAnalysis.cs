using System.Globalization;

namespace CommanderDeckBuilder.Core;

/// \brief What ScryLens says about a deck (Commanders and Mainboard).
/// \param Bracket The estimated Commander bracket.
/// \param Issues What makes the deck illegal or could not be read.
/// \param Roles What the cards do (ramp, removal…).
/// \param Gaps What the deck lacks.
/// \param Tags The most frequent Scryfall tags, with how many cards of the deck have them.
/// \param Combos The combos of Commander Spellbook in the deck.
/// \param Completers The cards that would complete a combo, those of the most played combos first.
/// \param DataDate The date of ScryLens's data ("2026-12-31").
public sealed record DeckAnalysis(
    DeckBracket Bracket,
    IReadOnlyList<string> Issues,
    IReadOnlyList<DeckRole> Roles,
    IReadOnlyList<DeckGap> Gaps,
    IReadOnlyList<ScryLensTag> Tags,
    DeckCombos Combos,
    IReadOnlyList<SimilarCard> Completers,
    string DataDate);

/// \brief The estimated Commander bracket.
/// \param Level From 1 to 5.
/// \param Label The name ("Bracket 3 — Clash").
/// \param Reasons Why.
public sealed record DeckBracket(int Level, string Label, IReadOnlyList<string> Reasons);

/// \brief The cards of the deck with a role.
/// \param Name The role ("Ramp").
/// \param Usual How many cards a deck usually has at least, or null when there is no usual number.
/// \param Cards The card names.
public sealed record DeckRole(string Name, int? Usual, IReadOnlyList<string> Cards)
{
    /// \brief Gets whether the deck has fewer cards than usual.
    public bool IsLow => Cards.Count < Usual;

    /// \brief Gets the count, next to the usual number if any ("3 / 8").
    public string CountText => Usual is { } usual ? $"{Cards.Count} / {usual}" : $"{Cards.Count}";

    /// \brief Gets the card names in a line.
    public string CardsText => string.Join(", ", Cards);
}

/// \brief Something the deck lacks.
/// \param Title The name ("Light on ramp").
/// \param Severity "high", "medium" or "low".
/// \param Summary The explanation.
/// \param Search Finds cards that fill the gap; null when there is nothing to add.
public sealed record DeckGap(string Title, string Severity, string Summary, ScryLensSearch? Search);

/// \brief The combos of the deck, the most played first.
/// \param CompleteCount How many are complete; the list may be shorter.
/// \param NeedMoreCount How many also need a kind of card (e.g. "a sacrifice outlet"); the list may be shorter.
/// \param Complete The combos with every card in the deck.
/// \param NeedMore The combos that also need a kind of card.
public sealed record DeckCombos(int CompleteCount, int NeedMoreCount, IReadOnlyList<DeckCombo> Complete, IReadOnlyList<DeckCombo> NeedMore);

/// \brief A combo of Commander Spellbook.
/// \param Cards The card names.
/// \param Result What it does ("Infinite mana").
/// \param Popularity In how many decks it is played.
/// \param HasPrerequisites Whether something must be true before it starts.
/// \param Address Its page, with the steps.
public sealed record DeckCombo(IReadOnlyList<string> Cards, string Result, int Popularity, bool HasPrerequisites, Uri? Address)
{
    /// \brief Gets the card names in a line.
    public string CardsText => string.Join(" + ", Cards);

    /// \brief The data counts no further: a combo with this popularity is played in as many decks or more.
    private const int CountedPopularity = ushort.MaxValue;

    /// \brief Gets how much it is played and whether it needs something before it starts.
    public string DetailsText =>
        (Popularity >= CountedPopularity ? "Played in more than 65,000 decks" : string.Create(CultureInfo.InvariantCulture, $"Played in {Popularity:N0} decks"))
        + (HasPrerequisites ? " · has prerequisites" : string.Empty);
}
