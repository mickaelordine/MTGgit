using System.Text.RegularExpressions;

namespace CommanderDeckBuilder.Core;

/// \brief Recognizes the important effects of a card (draw, destroy, +1/+1 counters, indestructible, …) in its rules text.
public static class CardEffects
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled;

    /// \brief "target", "up to one other target", "all", "each".
    private const string Chosen = @"(up to \w+ )?(another |other |one or more )?(target|all|each)\b";

    private static readonly Regex ReminderText = new(@"\([^)]*\)", Options);

    /// \brief Keyword abilities: the effect has the name of the keyword and counts when the card has or gives it.
    private static readonly string[] Keywords =
    [
        "Indestructible", "Flying", "Trample", "Haste", "Vigilance", "Lifelink", "Deathtouch", "Menace", "Flash", "Ward", "First strike",
        "Double strike", "Reach", "Defender", "Cycling", "Proliferate", "Cascade", "Convoke", "Flashback", "Infect", "Prowess", "Storm",
        "Scry", "Surveil", "Investigate", "Annihilator", "Affinity", "Delve", "Kicker", "Morph", "Myriad", "Persist", "Undying", "Phasing",
    ];

    /// \brief The effects in the order they are shown.
    private static readonly (string Name, Regex Rule)[] Rules =
    [
        Rule("Draw", @"(?<!\bwhenever [^.,]*)\bdraws? (a|an|one|two|three|four|five|six|seven|x|that many|cards?)\b[^.]*?\bcards?\b|(?<!\bwhenever [^.,]*)\bdraws? cards\b"),
        Rule("Draw trigger", @"\bwhenever [^.,]*\bdraws?\b"),
        Rule("Discard", @"\bdiscards?\b"),
        Rule("Mill", @"\bmills?\b"),
        Rule("Destroy", $@"\bdestroy {Chosen}"),
        Rule("Exile", $@"\bexile {Chosen}(?![^.]*\bgraveyards?\b)(?![^.]*\breturns? )[^.]*\b(creatures?|permanents?|artifacts?|enchantments?|planeswalkers?|tokens?)\b"),
        Rule("Board wipe", @"\b(destroy|exile) (all|each)\b(?![^.]*\b(graveyards?|cards?)\b)|\ball creatures get -|\bdamage to each (other )?creature\b"),
        Rule("Bounce", @"\breturn [^.]*\bto (its|their) owners?'s?'? hands?\b(?<!\bgraveyard\b[^.]*)"),
        Rule("Counterspell", @"\bcounter (up to \w+ )?(target|all|each|that spell)\b"),
        Rule("Damage", @"\bdeals? (\d+|x|that much|twice that much) damage\b|\bdeals? damage equal\b"),
        Rule("Combat damage trigger", @"\bdeals? combat damage to (a|an|one or more) (player|opponent)"),
        Rule("Fight", @"\bfights?\b"),
        Rule("Theft", @"\bgains? control of\b"),
        Rule("Tax", @"\bunless (that player|they|its controller|their controller) pays?\b|\bmay pay (\{[^}]+\})+\. if (that player|the player|they) (doesn't|don't)|\bspells? [^.]*\bcosts? (\{[^}]+\})+ more\b"),
        Rule("Protection", @"\bprotection from\b"),
        Rule("Hexproof", @"\b(hexproof|shroud)\b"),
        Rule("+1/+1 counters", @"\+1/\+1 counters?\b"),
        Rule("-1/-1 counters", @"-1/-1 counters?\b"),
        Rule("Team pump", @"\bcreatures you control\b[^.]*\b(get|have|gain)\b"),
        Rule("Tokens", @"\bcreates?\b[^.]*\btokens?\b"),
        Rule("Treasure", @"\btreasures?\b"),
        Rule("Doubling", @"\b(twice|double) (that many|that much|the number|the amount)\b|\bthat many plus\b|\btriggers an additional time\b"),
        Rule("Mana", @"\badds? (\{|(one|two|three|four|five|six|x|that much) mana\b|an amount of|an additional)"),
        Rule("Land ramp", @"\bsearch your library for [^.]*\b(lands?|plains|island|swamp|mountain|forest)\b[^.]*\bonto the battlefield\b|\bplay (an|two|three) additional lands?\b"),
        Rule("Tutor", @"\bsearch your library for (?![^.]*\b(lands?|plains|island|swamp|mountain|forest)\b)"),
        Rule("Landfall", @"\blandfall\b|\blands? you control enters?\b"),
        Rule("Reanimate", @"\b(return|put) [^.]*\bgraveyards?\b[^.]*\b(to|onto) the battlefield\b"),
        Rule("Recursion", @"\breturn [^.]*\bgraveyard to (your|their|its owner's) hand\b"),
        Rule("Graveyard hate", @"\bexile [^.]*\bgraveyards?\b(?![^.]*\byou may (cast|play)\b)"),
        Rule("Sacrifice outlet", @"\bsacrifice (a|an|another|x|two|three|one or more)\b[^.:]*:"),
        Rule("Edict", @"\b(players?|opponents?|controller) sacrifices?\b"),
        Rule("Death trigger", @"\b(whenever|when) [^.]*\b(dies|die)\b"),
        Rule("Enters trigger", @"\b(whenever|when) [^.,]*\benters?\b"),
        Rule("Attack trigger", @"\bwhenever [^.,]*\battacks?\b"),
        Rule("Cast trigger", @"\bwhenever [^.,]*\bcasts?\b"),
        Rule("Upkeep trigger", @"\bat the beginning of [^.,]*\bupkeep\b"),
        Rule("Life loss", @"\bloses? (\d+|x|that much|half|life equal)\b"),
        Rule("Life gain", @"\bgains? (\d+|x|that much) life\b|\bgains? life equal\b"),
        Rule("Blink", @"\bexile [^.]*(, then|\.) return (it|that card|them|those cards|the exiled cards?)\b[^.]*\bbattlefield\b"),
        Rule("Extra turn", @"\bextra turns?\b"),
        Rule("Extra combat", @"\badditional combat phase\b"),
        Rule("Copy", @"\bcop(y|ies)\b"),
        Rule("Cost reduction", @"\bcosts? (\{[^}]+\})+ less\b"),
        Rule("Free cast", @"\bwithout paying (its|their) mana costs?\b"),
        Rule("Untap", @"\buntap (target|all|each|another|up to|it|that|those|~)\b"),
        Rule("Unblockable", @"\bcan't be blocked\b"),
        Rule("Can't attack or block", @"\bcan't (attack|block)\b(?<!~ can't (attack|block))"),
        Rule("Equipment", @"\bequipped creature\b"),
        Rule("Aura", @"\benchanted (creature|permanent)\b"),
        .. Keywords.Select(keyword => Rule(keyword, $@"\b{keyword}\b")),
    ];

    /// \brief Finds the effects of a card.
    /// \param name The card name (its own name in the text is not an effect).
    /// \param rulesText The Oracle text, or null.
    /// \return The effect names, in the order they are shown.
    public static IReadOnlyList<string> Of(string name, string? rulesText)
    {
        ArgumentNullException.ThrowIfNull(name);
        return OfNormalized(Normalize(name, rulesText));
    }

    /// \brief Finds the effects in a text already normalized.
    internal static IReadOnlyList<string> OfNormalized(string text) =>
        text.Length == 0 ? [] : Rules.Where(rule => rule.Rule.IsMatch(text)).Select(rule => rule.Name).ToArray();

    /// \brief Leaves the reminder text out and writes "~" for the card's own name (each face, also in its short form).
    internal static string Normalize(string name, string? rulesText)
    {
        if (string.IsNullOrWhiteSpace(rulesText))
        {
            return string.Empty;
        }

        var text = ReminderText.Replace(rulesText, string.Empty);
        foreach (var face in name.Split(" // ", StringSplitOptions.RemoveEmptyEntries))
        {
            text = text.Replace(face, "~", StringComparison.Ordinal);
            var comma = face.IndexOf(',', StringComparison.Ordinal);
            if (comma > 0)
            {
                text = text.Replace(face[..comma], "~", StringComparison.Ordinal);
            }
        }

        return text.Trim();
    }

    private static (string Name, Regex Rule) Rule(string name, string pattern) => (name, new Regex(pattern, Options));
}
