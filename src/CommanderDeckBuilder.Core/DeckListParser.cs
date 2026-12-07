using System.Globalization;
using System.Text.RegularExpressions;

namespace CommanderDeckBuilder.Core;

/// \brief The section a deck-list line was written under.
public enum DeckListSection
{
    /// \brief Before any header: the Commander may be the first line(s), the rest is the Mainboard.
    Unspecified,

    /// \brief Under "Commander:".
    Commander,

    /// \brief Under "Deck:" / "Mainboard:".
    Mainboard,

    /// \brief Under "Sideboard:".
    Sideboard,

    /// \brief Under "Considering:" / "Maybeboard:".
    Considering,
}

/// \brief One card line of a deck list.
/// \param LineNumber The 1-based line number in the pasted text.
/// \param Section The section the line belongs to.
/// \param Quantity The number of copies (at least 1).
/// \param Name The card name as written.
/// \param SetCode The set code of a Moxfield line, or null.
/// \param CollectorNumber The collector number of a Moxfield line, or null.
/// \param Tags The #tags as written (`#name` local, `#!name` global).
public sealed record DeckListLine(
    int LineNumber,
    DeckListSection Section,
    int Quantity,
    string Name,
    string? SetCode,
    string? CollectorNumber,
    IReadOnlyList<string> Tags);

/// \brief A line that could not be used, and why.
/// \param LineNumber The 1-based line number (0 when the problem is not tied to a line).
/// \param Text The line as written.
/// \param Message What is wrong.
public sealed record DeckListProblem(int LineNumber, string Text, string Message);

/// \brief A parsed deck list: the card lines and the lines that could not be read.
/// \param Lines The card lines in order.
/// \param Problems The malformed lines.
public sealed record ParsedDeckList(IReadOnlyList<DeckListLine> Lines, IReadOnlyList<DeckListProblem> Problems);

/// \brief Reads plain-text (`1 Sol Ring`) and Moxfield (`1 Sol Ring (CMM) 214 *F* #ramp`) deck lists.
public static partial class DeckListParser
{
    /// \brief Parses a deck list; malformed lines are reported, never thrown.
    /// \param text The pasted text.
    /// \return The card lines and the problems.
    public static ParsedDeckList Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lines = new List<DeckListLine>();
        var problems = new List<DeckListProblem>();
        var section = DeckListSection.Unspecified;
        var rawLines = text.Split('\n');
        for (var index = 0; index < rawLines.Length; index++)
        {
            var raw = rawLines[index].Trim();
            var lineNumber = index + 1;
            if (raw.Length == 0)
            {
                continue;
            }

            if (SectionOf(raw) is { } header)
            {
                section = header;
                continue;
            }

            var match = CardLine().Match(raw);
            if (!match.Success)
            {
                problems.Add(new DeckListProblem(lineNumber, raw, "Not a deck list line (expected \"1 Card Name\")."));
                continue;
            }

            if (!int.TryParse(match.Groups["qty"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var quantity) || quantity < 1)
            {
                problems.Add(new DeckListProblem(lineNumber, raw, "The quantity must be at least 1."));
                continue;
            }

            lines.Add(new DeckListLine(
                lineNumber,
                section,
                quantity,
                match.Groups["name"].Value.Trim(),
                match.Groups["set"].Success ? match.Groups["set"].Value : null,
                match.Groups["cn"].Success ? match.Groups["cn"].Value : null,
                match.Groups["tags"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)));
        }

        return new ParsedDeckList(lines, problems);
    }

    private static DeckListSection? SectionOf(string line) =>
        Header().Match(line) is { Success: true } match
            ? match.Groups["name"].Value.ToLowerInvariant() switch
            {
                "commander" or "commanders" => DeckListSection.Commander,
                "deck" or "main" or "mainboard" => DeckListSection.Mainboard,
                "sideboard" => DeckListSection.Sideboard,
                _ => DeckListSection.Considering,
            }
            : null;

    [GeneratedRegex(@"^(?<name>commanders?|deck|main|mainboard|sideboard|considering|maybeboard)\s*:?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Header();

    // The grammar given by issue #7.
    [GeneratedRegex(@"^(?<qty>\d+)x?\s+(?<name>[^\(\r\n#]+?)(?:\s+\((?<set>[A-Za-z0-9]+)\)\s+(?<cn>[^\s#\*]+))?(?:\s+\*[A-Z]+\*)?(?<tags>(?:\s+#[^\s#]+)*)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex CardLine();
}
