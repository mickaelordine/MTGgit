using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.UI;

/// \brief A card as the playtest table shows it: the game's copy plus its picture.
/// \param Card The copy in the game.
/// \param ImagePath The cached picture of the face it shows (the back of a transformed card), or null.
/// \param IsMarkedForBottom Whether it is chosen to go to the bottom when the hand is kept.
/// \param IsSelected Whether it is in the selection of the battlefield (actions on it act on every selected card).
public sealed record PlaytestCardView(PlaytestCard Card, string? ImagePath, bool IsMarkedForBottom = false, bool IsSelected = false)
{
    /// \brief Gets the card name.
    public string Name => Card.Card.Name;

    /// \brief Gets whether the card is tapped (shown turned 90°).
    public bool IsTapped => Card.Tapped;

    /// \brief Gets the distance of the card from the left edge of the battlefield table (0 off the battlefield).
    public double X => Card.Position?.X ?? 0;

    /// \brief Gets the distance of the card from the top edge of the battlefield table (0 off the battlefield).
    public double Y => Card.Position?.Y ?? 0;

    /// \brief Gets whether the card is face down (its back is shown).
    public bool FaceDown => Card.FaceDown;

    /// \brief Gets the +1/+1 counters (bottom-right, as "+N/+N"), or null without any.
    public PlaytestCounterView? PlusOne => CounterOf(PlaytestCounterView.PlusOne);

    /// \brief Gets the plain counters (bottom-left, as a bare number), or null without any.
    public PlaytestCounterView? Counter => CounterOf(PlaytestCounterView.Plain);

    /// \brief Gets whether the card is double-faced with a back picture (the menu offers "Transform").
    public bool CanTransform { get; init; }

    /// \brief Gets whether the card can get counters (battlefield cards only).
    public bool CanHaveCounters => Card.Position is not null;

    private PlaytestCounterView? CounterOf(string type) =>
        Card.Counters.TryGetValue(type, out var count) ? new PlaytestCounterView(Card.InstanceId, type, count) : null;
}
