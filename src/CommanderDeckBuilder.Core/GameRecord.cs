namespace CommanderDeckBuilder.Core;

/// \brief How a deck did at your table: its wins and losses, and the win rate they give.
/// \details Library data, like the deck name: it is not part of the deck's cards, commits or dirty state.
public readonly record struct GameRecord
{
    /// \brief Creates a record.
    /// \param wins The games won (0 or more).
    /// \param losses The games lost (0 or more).
    public GameRecord(int wins, int losses)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(wins);
        ArgumentOutOfRangeException.ThrowIfNegative(losses);
        Wins = wins;
        Losses = losses;
    }

    /// \brief Gets the record of a deck that has played no games.
    public static GameRecord None => default;

    /// \brief Gets the games won.
    public int Wins { get; }

    /// \brief Gets the games lost.
    public int Losses { get; }

    /// \brief Gets the games played.
    public int Games => Wins + Losses;

    /// \brief Gets the share of games won (0 to 1), or null before the first game.
    public double? WinRate => Games == 0 ? null : (double)Wins / Games;

    /// \brief Gets the record with one more win.
    public GameRecord WithWin() => new(Wins + 1, Losses);

    /// \brief Gets the record with one more loss.
    public GameRecord WithLoss() => new(Wins, Losses + 1);

    /// \brief Gets the record with one win less (undoes a wrong click; never below 0).
    public GameRecord WithoutWin() => new(Math.Max(0, Wins - 1), Losses);

    /// \brief Gets the record with one loss less (undoes a wrong click; never below 0).
    public GameRecord WithoutLoss() => new(Wins, Math.Max(0, Losses - 1));
}
