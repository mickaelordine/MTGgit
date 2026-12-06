using System.Text.RegularExpressions;

namespace CommanderDeckBuilder.Core;

/// \brief Decides whether two Commanders can lead a deck together (Partner, Partner with, Partner variants,
///        Friends forever, Choose a Background, Doctor's companion), reading only type line and Oracle text.
public static partial class CommanderPairing
{
    private enum Kind
    {
        None,
        Partner,
        PartnerWith,
        PartnerVariant,
        FriendsForever,
        ChooseABackground,
        Background,
        DoctorsCompanion,
        Doctor,
    }

    private readonly record struct Ability(Kind Kind, string Qualifier = "");

    /// \brief Determines whether a Commander allows a second Commander at all.
    /// \param commander The Commander card.
    /// \return True when the card has a pairing ability or is a Background or a Doctor.
    public static bool AllowsSecondCommander(CardSearchResult commander)
    {
        ArgumentNullException.ThrowIfNull(commander);
        return AbilityOf(commander).Kind != Kind.None;
    }

    /// \brief Starts a deck from catalog Commanders, enforcing that the second one legally pairs with the first.
    /// \param primary The primary Commander.
    /// \param secondary The second Commander, if any.
    /// \return A new, clean deck led by the Commander(s).
    /// \exception ArgumentException Thrown when the second Commander cannot pair with the primary one.
    public static Deck CreateDeck(CardSearchResult primary, CardSearchResult? secondary)
    {
        ArgumentNullException.ThrowIfNull(primary);
        var secondaryCommander = secondary is null
            ? null
            : ToDeckCommander(secondary, SecondaryMechanic(primary, secondary)
                ?? throw new ArgumentException($"{secondary.Name} cannot pair with {primary.Name}.", nameof(secondary)));

        return Deck.Create(ToDeckCommander(primary, DeckCommanderMechanic.Primary), secondaryCommander);
    }

    private static DeckCommander ToDeckCommander(CardSearchResult card, DeckCommanderMechanic mechanic) =>
        new(card.Name, ColorIdentity.Parse(card.ColorIdentity), mechanic);

    /// \brief Gets the mechanic under which a second Commander joins the first, if the pair is legal.
    /// \param first The primary Commander.
    /// \param second The candidate secondary Commander.
    /// \return The pairing mechanic, or null when the two cards cannot lead a deck together.
    public static DeckCommanderMechanic? SecondaryMechanic(CardSearchResult first, CardSearchResult second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        if (SameCard(first, second))
        {
            return null;
        }

        var a = AbilityOf(first);
        var b = AbilityOf(second);
        return (a.Kind, b.Kind) switch
        {
            (Kind.Partner, Kind.Partner) => DeckCommanderMechanic.Partner,
            (Kind.FriendsForever, Kind.FriendsForever) => DeckCommanderMechanic.Partner,
            (Kind.PartnerVariant, Kind.PartnerVariant) when Same(a.Qualifier, b.Qualifier) => DeckCommanderMechanic.Partner,
            (Kind.PartnerWith, _) when Same(a.Qualifier, second.Name) => DeckCommanderMechanic.Partner,
            (Kind.ChooseABackground, Kind.Background) or (Kind.Background, Kind.ChooseABackground) => DeckCommanderMechanic.Background,
            (Kind.DoctorsCompanion, Kind.Doctor) or (Kind.Doctor, Kind.DoctorsCompanion) => DeckCommanderMechanic.DoctorsCompanion,
            _ => null,
        };
    }

    private static Ability AbilityOf(CardSearchResult card)
    {
        foreach (var line in AbilityLines(card.OracleText))
        {
            if (line.StartsWith("Partner with ", StringComparison.OrdinalIgnoreCase))
            {
                return new Ability(Kind.PartnerWith, line["Partner with ".Length..].Trim());
            }

            var variant = PartnerVariantPattern().Match(line);
            if (variant.Success)
            {
                return new Ability(Kind.PartnerVariant, variant.Groups["variant"].Value.Trim());
            }

            foreach (var keyword in line.Split(',', StringSplitOptions.TrimEntries))
            {
                var kind = keyword.ToLowerInvariant() switch
                {
                    "partner" => Kind.Partner,
                    "friends forever" => Kind.FriendsForever,
                    "choose a background" => Kind.ChooseABackground,
                    "doctor's companion" => Kind.DoctorsCompanion,
                    _ => Kind.None,
                };
                if (kind != Kind.None)
                {
                    return new Ability(kind);
                }
            }
        }

        var subtypes = Subtypes(card.TypeLine);
        if (subtypes.Contains("Background", StringComparer.OrdinalIgnoreCase))
        {
            return new Ability(Kind.Background);
        }

        return subtypes.Contains("Doctor", StringComparer.OrdinalIgnoreCase)
            ? new Ability(Kind.Doctor)
            : new Ability(Kind.None);
    }

    /// \brief Splits rules text into ability lines without reminder text, with typographic apostrophes normalized.
    private static IEnumerable<string> AbilityLines(string? oracleText) => (oracleText ?? string.Empty)
        .Replace('’', '\'')
        .Split('\n')
        .Select(line => ReminderTextPattern().Replace(line, string.Empty).Trim())
        .Where(line => line.Length > 0);

    private static string[] Subtypes(string typeLine)
    {
        var dash = typeLine.IndexOf('—');
        return dash < 0
            ? []
            : typeLine[(dash + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static bool SameCard(CardSearchResult first, CardSearchResult second) =>
        string.Equals(first.OracleId, second.OracleId, StringComparison.Ordinal);

    private static bool Same(string left, string right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex ReminderTextPattern();

    [GeneratedRegex(@"^Partner\s*[—-]\s*(?<variant>.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex PartnerVariantPattern();
}
