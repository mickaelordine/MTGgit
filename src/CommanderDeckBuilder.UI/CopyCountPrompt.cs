using System.Globalization;

namespace CommanderDeckBuilder.UI;

/// \brief Asks how many copies "Add more…" adds (a whole number from 1 to 99).
public static class CopyCountPrompt
{
    /// \brief The message shown when the typed text is not a valid number of copies.
    public const string InvalidMessage = "Type a whole number from 1 to 99.";

    /// \brief Asks the user for a number of copies.
    /// \param dialogs Shows the question.
    /// \param cardName The card the copies are of.
    /// \param count The number of copies, when the answer is valid.
    /// \param error Why the answer was refused; null when it was valid or the user cancelled.
    /// \return True when a valid number was typed.
    public static bool TryAsk(IDialogService dialogs, string cardName, out int count, out string? error)
    {
        ArgumentNullException.ThrowIfNull(dialogs);
        count = 0;
        error = null;
        if (dialogs.AskText($"How many copies of {cardName} to add?", "1") is not { } answer)
        {
            return false;
        }

        if (!int.TryParse(answer.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out count) || count is < 1 or > 99)
        {
            error = InvalidMessage;
            return false;
        }

        return true;
    }
}
