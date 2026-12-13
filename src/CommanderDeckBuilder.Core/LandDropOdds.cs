namespace CommanderDeckBuilder.Core;

/// \brief The odds of the land drops, as edhpowerlevel.com shows them: mana screw, mana flood and the sweet spot.
/// \details In Commander everybody draws on turn 1, so by turn t the cards seen are the opening seven plus t.
/// \param Screw The chance of missing the land drops (0…1).
/// \param Flood The chance of too many lands in hand (0…1).
/// \param SweetSpot The chance of neither (0…1).
public sealed record LandDropOdds(double Screw, double Flood, double SweetSpot)
{
    /// \brief Computes the three odds; an empty library has none.
    /// \param librarySize The cards of the library.
    /// \param lands The lands among them.
    /// \param missingDrops Screw: how many land drops missed (1 or more).
    /// \param targetLands Screw: the lands to play (1 or more).
    /// \param excessLands Flood: how many lands too many in hand (1 or more).
    /// \param floodTurn Flood: the turn (1 or more).
    /// \return The odds.
    public static LandDropOdds Of(int librarySize, int lands, int missingDrops, int targetLands, int excessLands, int floodTurn)
    {
        if (librarySize == 0)
        {
            return new LandDropOdds(0, 0, 0);
        }

        var screw = ScrewChance(librarySize, lands, missingDrops, targetLands);
        var flood = FloodChance(librarySize, lands, excessLands, floodTurn);
        // The events never overlap: a flood has more lands in fewer cards than a screw allows.
        return new LandDropOdds(screw, flood, Math.Max(0, 1 - screw - flood));
    }

    /// \brief Missing the given land drops or more before playing the target lands: fewer than the target lands
    ///        among the cards seen by turn target + missing − 1.
    /// \param librarySize The cards of the library.
    /// \param lands The lands among them.
    /// \param missingDrops How many land drops missed (1 or more).
    /// \param targetLands The lands to play (1 or more).
    /// \return A probability from 0 to 1.
    public static double ScrewChance(int librarySize, int lands, int missingDrops, int targetLands)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(missingDrops, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(targetLands, 1);
        return Hypergeometric.AtMost(librarySize, lands, CardsSeenBy(targetLands + missingDrops - 1), targetLands - 1);
    }

    /// \brief Having the given excess lands or more in hand on a turn: at least turn + excess lands among the cards
    ///        seen by that turn (one land played per turn).
    /// \param librarySize The cards of the library.
    /// \param lands The lands among them.
    /// \param excessLands How many lands too many (1 or more).
    /// \param turn The turn (1 or more).
    /// \return A probability from 0 to 1.
    public static double FloodChance(int librarySize, int lands, int excessLands, int turn)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(excessLands, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(turn, 1);
        return 1 - Hypergeometric.AtMost(librarySize, lands, CardsSeenBy(turn), turn + excessLands - 1);
    }

    private static int CardsSeenBy(int turn) => PlaytestState.OpeningHandSize + turn;
}
