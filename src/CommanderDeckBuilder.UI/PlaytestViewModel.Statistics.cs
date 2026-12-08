using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief The statistics panel of the playtest table: simulated opening hands and the odds of drawing a card.
public sealed partial class PlaytestViewModel
{
    private const int SimulatedHands = 1000;
    private IReadOnlyList<string> _oddsCards = [];

    /// \brief Gets the opening hands simulated for the deck being played, or null before the panel is opened.
    [ObservableProperty]
    private OpeningHandStatistics? _statistics;

    /// \brief Simulates 1000 opening hands of the deck (the seed of the game, so the numbers are repeatable).
    [RelayCommand]
    private void ShowStatistics() => Statistics = OpeningHandStatistics.Simulate(State.DeckCards, SimulatedHands, State.Seed);

    /// \brief Gets or sets the card for the odds.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Odds))]
    private string? _oddsCard;

    /// \brief Gets or sets the turn for the odds (1 or more).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Odds))]
    private int _oddsTurn = 1;

    /// \brief Gets or sets whether the odds are for playing first (no draw on turn 1).
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Odds))]
    private bool _oddsOnThePlay = true;

    /// \brief Gets the names of the deck's library cards, to choose the card of the odds (the same list for the whole game).
    public IReadOnlyList<string> OddsCards => _oddsCards;

    /// \brief Gets the probability (0 to 1) of having seen at least one copy of the chosen card by the chosen turn.
    public double Odds
    {
        get
        {
            var copies = State.DeckCards.Count(card => string.Equals(card.Name, OddsCard, StringComparison.OrdinalIgnoreCase));
            return copies == 0 ? 0 : Hypergeometric.AtLeastOneByTurn(State.DeckCards.Length, copies, Math.Max(1, OddsTurn), OddsOnThePlay);
        }
    }

    /// \brief Forgets the statistics of the previous game and lists the cards of the new one.
    private void ResetStatistics()
    {
        Statistics = null;
        OddsCard = null;
        _oddsCards = State.DeckCards.Select(card => card.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();
    }
}
