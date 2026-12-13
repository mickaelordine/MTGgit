namespace CommanderDeckBuilder.Core;

/// \brief The odds of drawing a card: the hypergeometric distribution of copies among the cards seen.
public static class Hypergeometric
{
    /// \brief Gets the probability that at least one copy is among the cards seen.
    /// \param deckSize The cards in the library at the start.
    /// \param copies The copies of the card in it.
    /// \param cardsSeen How many cards were seen (drawn) from the top.
    /// \return A probability from 0 to 1.
    public static double AtLeastOne(int deckSize, int copies, int cardsSeen)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(deckSize, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(copies);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(copies, deckSize);
        ArgumentOutOfRangeException.ThrowIfNegative(cardsSeen);
        var none = 1.0;
        for (var seen = 0; seen < Math.Min(cardsSeen, deckSize); seen++)
        {
            none *= (double)(deckSize - copies - seen) / (deckSize - seen);
        }

        return 1 - none;
    }

    /// \brief Gets the probability of having seen at least one copy by a turn: the opening seven plus one draw per turn
    /// (on the play the first turn has no draw).
    /// \param deckSize The cards in the library at the start.
    /// \param copies The copies of the card in it.
    /// \param turn The turn (1 or more).
    /// \param onThePlay Whether you play first.
    /// \return A probability from 0 to 1.
    public static double AtLeastOneByTurn(int deckSize, int copies, int turn, bool onThePlay)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(turn, 1);
        return AtLeastOne(deckSize, copies, PlaytestState.OpeningHandSize + turn - (onThePlay ? 1 : 0));
    }

    /// \brief Gets the probability of seeing at most k copies among the cards seen.
    /// \param deckSize The cards in the library at the start.
    /// \param copies The copies of the card in it.
    /// \param cardsSeen How many cards were seen from the top (capped at the library).
    /// \param k The most copies allowed (negative: impossible).
    /// \return A probability from 0 to 1.
    public static double AtMost(int deckSize, int copies, int cardsSeen, int k)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(deckSize, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(copies);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(copies, deckSize);
        ArgumentOutOfRangeException.ThrowIfNegative(cardsSeen);
        var seen = Math.Min(cardsSeen, deckSize);
        var total = 0.0;
        for (var hits = 0; hits <= Math.Min(k, seen); hits++)
        {
            total += Exactly(deckSize, copies, seen, hits);
        }

        return Math.Clamp(total, 0, 1);
    }

    /// \brief P(exactly hits copies among seen cards), from log binomials so a 99-card deck never overflows.
    private static double Exactly(int deckSize, int copies, int seen, int hits)
    {
        if (hits > copies || seen - hits > deckSize - copies)
        {
            return 0;
        }

        return Math.Exp(LogChoose(copies, hits) + LogChoose(deckSize - copies, seen - hits) - LogChoose(deckSize, seen));
    }

    private static double LogChoose(int n, int k)
    {
        var log = 0.0;
        for (var i = 1; i <= k; i++)
        {
            log += Math.Log(n - k + i) - Math.Log(i);
        }

        return log;
    }
}
