using System.Text.RegularExpressions;

namespace CommanderDeckBuilder.Core;

/// \brief The colored pips of a mana cost, per color (WUBRG).
public sealed class ManaPips
{
    /// \brief The five colors in the traditional order.
    public const string Wubrg = "WUBRG";

    private readonly double[] _pips;

    internal ManaPips(double[] pips)
    {
        _pips = pips;
        Colors = Wubrg.Where((_, index) => pips[index] > 0).ToArray();
        Total = pips.Sum();
    }

    /// \brief Gets the pips of one color.
    /// \param color W, U, B, R or G.
    /// \return The pips (a hybrid symbol gives a share).
    public double this[char color] => _pips[Wubrg.IndexOf(char.ToUpperInvariant(color))];

    /// \brief Gets the colors with at least a share of a pip, in WUBRG order.
    public IReadOnlyList<char> Colors { get; }

    /// \brief Gets the colored pips of every color together.
    public double Total { get; }
}

/// \brief Reads the colored mana symbols of a mana cost (`{3}{G}{G}`, `{W/U}`, `{G/P}`, `{1}{R} // {2}{U}`).
public static partial class ManaSymbols
{
    /// \brief Counts the colored pips of a mana cost.
    /// \details A colored symbol is one pip; a hybrid symbol shares one pip among its colors ({W/U} = ½ W + ½ U);
    ///          Phyrexian ({G/P}) and {2/G} symbols are one pip of their color; generic, {C}, {X} and {S} count nothing.
    /// \param manaCost The mana cost, or null for a card without one.
    /// \return The pips.
    public static ManaPips Parse(string? manaCost)
    {
        var pips = new double[ManaPips.Wubrg.Length];
        foreach (Match symbol in Symbol().Matches(manaCost ?? string.Empty))
        {
            var colors = symbol.Groups[1].Value.ToUpperInvariant().Split('/')
                .Select(part => part.Length == 1 ? ManaPips.Wubrg.IndexOf(part[0]) : -1)
                .Where(index => index >= 0)
                .ToArray();
            foreach (var index in colors)
            {
                pips[index] += 1.0 / colors.Length;
            }
        }

        return new ManaPips(pips);
    }

    [GeneratedRegex(@"\{([^}]*)\}", RegexOptions.CultureInvariant)]
    private static partial Regex Symbol();
}
