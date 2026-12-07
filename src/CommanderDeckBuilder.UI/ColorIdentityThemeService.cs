using System.Windows;
using System.Windows.Media;
using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.UI;

/// \brief Switches the application theme brushes to the palette of a Commander color identity.
public interface IColorIdentityThemeService
{
    /// \brief Gets the identity whose palette is currently applied.
    ColorIdentity CurrentIdentity { get; }

    /// \brief Replaces the theme brushes with the palette of an identity.
    /// \param identity The effective Commander color identity.
    void Apply(ColorIdentity identity);
}

/// \brief Writes the identity palette into a resource dictionary read through {DynamicResource}.
public sealed class ColorIdentityThemeService : IColorIdentityThemeService
{
    /// \brief Resource key of the primary identity brush.
    public const string PrimaryBrushKey = "ThemePrimaryBrush";

    /// \brief Resource key of the secondary identity brush.
    public const string SecondaryBrushKey = "ThemeSecondaryBrush";

    /// \brief Resource key of the accent identity brush.
    public const string AccentBrushKey = "ThemeAccentBrush";

    /// \brief Resource key of the accent as a Color (for effects such as the Commit glow).
    public const string AccentColorKey = "ThemeAccentColor";

    /// \brief Resource key of the header gradient brush.
    public const string HeaderGradientBrushKey = "ThemeHeaderGradientBrush";

    /// \brief Resource key of the card border brush.
    public const string CardBorderBrushKey = "ThemeCardBorderBrush";

    private readonly ResourceDictionary _resources;

    /// \brief Creates the service over the dictionary that holds the theme brushes.
    /// \param resources Usually Application.Current.Resources.
    public ColorIdentityThemeService(ResourceDictionary resources)
    {
        ArgumentNullException.ThrowIfNull(resources);
        _resources = resources;
    }

    /// <inheritdoc />
    public ColorIdentity CurrentIdentity { get; private set; }

    /// <inheritdoc />
    public void Apply(ColorIdentity identity)
    {
        var palette = IdentityPalette.For(identity);
        _resources[PrimaryBrushKey] = Solid(palette.Primary);
        _resources[SecondaryBrushKey] = Solid(palette.Secondary);
        _resources[AccentBrushKey] = Solid(palette.Accent);
        _resources[AccentColorKey] = palette.Accent;
        _resources[CardBorderBrushKey] = Solid(palette.CardBorder);
        _resources[HeaderGradientBrushKey] = Gradient(palette.HeaderGradient);
        CurrentIdentity = identity;
    }

    private static SolidColorBrush Solid(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    /// \brief Each color is a solid band, blended with its neighbours over a short edge only (a long gradient washed the colors out).
    private static LinearGradientBrush Gradient(IReadOnlyList<Color> colors)
    {
        var width = 1.0 / colors.Count;
        var blend = colors.Count > 1 ? width * 0.08 : 0;
        var stops = new GradientStopCollection(colors.SelectMany((color, index) => new[]
        {
            new GradientStop(color, index == 0 ? 0 : (index * width) + blend),
            new GradientStop(color, index == colors.Count - 1 ? 1 : ((index + 1) * width) - blend),
        }));
        var brush = new LinearGradientBrush(stops, new Point(0, 0), new Point(1, 0));
        brush.Freeze();
        return brush;
    }
}
