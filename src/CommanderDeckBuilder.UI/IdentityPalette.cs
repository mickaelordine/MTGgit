using System.Windows.Media;
using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.UI;

/// \brief The theme colors derived from a Commander color identity.
/// \param Primary Main identity color (first color in WUBRG order).
/// \param Secondary Second identity color, or a darker shade for mono-color identities.
/// \param Accent Highlight color (last identity color, or a lighter shade for mono-color identities).
/// \param CardBorder Border color of card tiles.
/// \param HeaderGradient Gradient stops of the header, at least two.
public sealed record IdentityPalette(
    Color Primary,
    Color Secondary,
    Color Accent,
    Color CardBorder,
    IReadOnlyList<Color> HeaderGradient)
{
    private static readonly Color ColorlessGrey = Color.FromRgb(0xA6, 0xA6, 0xA6);

    private static readonly IdentityPalette Colorless = Mono(ColorlessGrey);

    /// \brief Gets the base hue of a mana color, tuned to stay readable on dark and light backgrounds.
    /// \param color One of W, U, B, R, G.
    /// \return The hue of that color.
    public static Color ManaColor(char color) => char.ToUpperInvariant(color) switch
    {
        'W' => Color.FromRgb(0xF2, 0xE6, 0xC2),
        'U' => Color.FromRgb(0x2E, 0x7B, 0xC4),
        'B' => Color.FromRgb(0x6B, 0x5A, 0x7A),
        'R' => Color.FromRgb(0xD6, 0x3A, 0x2F),
        'G' => Color.FromRgb(0x2E, 0x8B, 0x57),
        _ => throw new ArgumentOutOfRangeException(nameof(color), color, "Not a mana color."),
    };

    /// \brief Derives the palette of a color identity; any of the 32 identities is supported.
    /// \param identity The effective Commander color identity.
    /// \return The palette of that identity.
    public static IdentityPalette For(ColorIdentity identity)
    {
        var colors = identity.ColorsInWubrgOrder().Select(ManaColor).ToArray();
        return colors.Length switch
        {
            0 => Colorless,
            1 => Mono(colors[0]),
            _ => new IdentityPalette(colors[0], colors[1], colors[^1], colors[0], colors),
        };
    }

    /// \brief A single-hue palette: darker shade as secondary, lighter shade as accent.
    private static IdentityPalette Mono(Color color) =>
        new(color, Darken(color), Lighten(color), color, [Darken(color), color]);

    private static Color Darken(Color color) => Mix(color, Colors.Black, 0.45);

    private static Color Lighten(Color color) => Mix(color, Colors.White, 0.35);

    private static Color Mix(Color color, Color other, double amount) => Color.FromRgb(
        (byte)Math.Round(color.R + ((other.R - color.R) * amount)),
        (byte)Math.Round(color.G + ((other.G - color.G) * amount)),
        (byte)Math.Round(color.B + ((other.B - color.B) * amount)));
}
