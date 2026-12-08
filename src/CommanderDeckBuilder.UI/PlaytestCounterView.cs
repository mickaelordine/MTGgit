namespace CommanderDeckBuilder.UI;

/// \brief Counters of one type on a table card, as a badge.
/// \param InstanceId The card.
/// \param Type The counter type: +1/+1 or the plain counter.
/// \param Count How many.
public sealed record PlaytestCounterView(int InstanceId, string Type, int Count)
{
    /// \brief The +1/+1 counter type.
    public const string PlusOne = "+1/+1";

    /// \brief The plain counter type: just a number that goes up and down.
    public const string Plain = "Counter";

    /// \brief Gets the badge text: "+2/+2" for +1/+1 counters, the bare number ("3") for plain counters.
    public string Text => Type == PlusOne ? $"+{Count}/+{Count}" : $"{Count}";
}
