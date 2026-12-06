using System.Windows;
using System.Windows.Media;

namespace CommanderDeckBuilder.UI;

/// \brief The base look of the application, under the Commander identity palette.
public enum BaseTheme
{
    /// \brief Dark backgrounds, light text (default).
    Dark,

    /// \brief Light backgrounds, dark text.
    Light,
}

/// \brief Switches the base (dark/light) theme brushes.
public interface IBaseThemeService
{
    /// \brief Gets the base theme currently applied.
    BaseTheme Current { get; }

    /// \brief Replaces the base brushes; the identity brushes are left untouched.
    /// \param theme The base theme to apply.
    void Apply(BaseTheme theme);
}

/// \brief Writes the base theme brushes into a resource dictionary read through {DynamicResource}.
public sealed class BaseThemeService : IBaseThemeService
{
    /// \brief Resource key of the window background brush.
    public const string BackgroundBrushKey = "WindowBackgroundBrush";

    /// \brief Resource key of the window text brush.
    public const string ForegroundBrushKey = "WindowForegroundBrush";

    private static readonly IReadOnlyDictionary<string, (Color Dark, Color Light)> Palette =
        new Dictionary<string, (Color Dark, Color Light)>
        {
            [BackgroundBrushKey] = (Rgb(0x20, 0x21, 0x24), Rgb(0xF7, 0xF7, 0xF8)),
            [ForegroundBrushKey] = (Rgb(0xF1, 0xF3, 0xF4), Rgb(0x20, 0x21, 0x24)),
            ["SurfaceBrush"] = (Rgb(0x2B, 0x2C, 0x30), Rgb(0xFF, 0xFF, 0xFF)),
            ["SurfaceAltBrush"] = (Rgb(0x35, 0x36, 0x3B), Rgb(0xEC, 0xED, 0xEF)),
            ["SurfaceHoverBrush"] = (Rgb(0x44, 0x46, 0x4C), Rgb(0xDF, 0xE1, 0xE5)),
            ["MutedForegroundBrush"] = (Rgb(0x9A, 0xA0, 0xA6), Rgb(0x5F, 0x63, 0x68)),
            ["DividerBrush"] = (Rgb(0x3C, 0x40, 0x43), Rgb(0xDA, 0xDC, 0xE0)),
            ["AccentBrush"] = (Rgb(0x8A, 0xB4, 0xF8), Rgb(0x1A, 0x73, 0xE8)),
            ["ViolationBrush"] = (Rgb(0xFF, 0x45, 0x3A), Rgb(0xD7, 0x00, 0x15)),
            ["WarningBrush"] = (Rgb(0xFF, 0xD6, 0x0A), Rgb(0xE0, 0xA8, 0x00)),
            ["AddedBrush"] = (Rgb(0x30, 0xD1, 0x58), Rgb(0x1E, 0x8E, 0x3E)),
            ["AddedBackgroundBrush"] = (Rgb(0x1F, 0x3B, 0x2A), Rgb(0xE3, 0xF5, 0xE8)),
            ["OverlayBackdropBrush"] = (Color.FromArgb(0xA0, 0x00, 0x00, 0x00), Color.FromArgb(0x70, 0x20, 0x21, 0x24)),
        };

    private readonly ResourceDictionary _resources;

    /// \brief Creates the service and applies the dark theme (the default).
    /// \param resources Usually Application.Current.Resources.
    public BaseThemeService(ResourceDictionary resources)
    {
        ArgumentNullException.ThrowIfNull(resources);
        _resources = resources;
        Apply(BaseTheme.Dark);
    }

    /// \brief Gets the resource keys owned by the base theme.
    public static IReadOnlyCollection<string> ResourceKeys => Palette.Keys.ToArray();

    /// <inheritdoc />
    public BaseTheme Current { get; private set; }

    /// <inheritdoc />
    public void Apply(BaseTheme theme)
    {
        foreach (var (key, colors) in Palette)
        {
            var brush = new SolidColorBrush(theme == BaseTheme.Light ? colors.Light : colors.Dark);
            brush.Freeze();
            _resources[key] = brush;
        }

        Current = theme;
    }

    private static Color Rgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);
}
