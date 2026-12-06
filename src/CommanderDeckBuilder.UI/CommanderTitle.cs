namespace CommanderDeckBuilder.UI;

/// \brief How a deck's Commanders are written everywhere (Home row, builder header, suggested deck name).
public static class CommanderTitle
{
    /// \brief Joins Commander names as "A + B".
    /// \param names The Commander names, primary first.
    /// \return The title.
    public static string Join(IEnumerable<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        return string.Join(" + ", names);
    }
}
