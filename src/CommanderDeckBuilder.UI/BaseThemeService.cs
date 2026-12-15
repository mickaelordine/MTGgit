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
            // Apple system colors (macOS / iOS): grouped backgrounds, elevated surfaces, system blue, red, yellow, green.
            [BackgroundBrushKey] = (Rgb(0x1C, 0x1C, 0x1E), Rgb(0xF2, 0xF2, 0xF7)),
            [ForegroundBrushKey] = (Rgb(0xF5, 0xF5, 0xF7), Rgb(0x1D, 0x1D, 0x1F)),
            ["SurfaceBrush"] = (Rgb(0x2C, 0x2C, 0x2E), Rgb(0xFF, 0xFF, 0xFF)),
            ["SurfaceAltBrush"] = (Rgb(0x3A, 0x3A, 0x3C), Rgb(0xE9, 0xE9, 0xEE)),
            ["SurfaceHoverBrush"] = (Rgb(0x48, 0x48, 0x4A), Rgb(0xDC, 0xDC, 0xE1)),
            ["MutedForegroundBrush"] = (Rgb(0x98, 0x98, 0x9F), Rgb(0x6E, 0x6E, 0x73)),
            ["DividerBrush"] = (Rgb(0x38, 0x38, 0x3A), Rgb(0xD8, 0xD8, 0xDC)),
            ["AccentBrush"] = (Rgb(0x0A, 0x84, 0xFF), Rgb(0x00, 0x7A, 0xFF)),
            ["OnAccentBrush"] = (Rgb(0xFF, 0xFF, 0xFF), Rgb(0xFF, 0xFF, 0xFF)),
            ["ViolationBrush"] = (Rgb(0xFF, 0x45, 0x3A), Rgb(0xFF, 0x3B, 0x30)),
            ["WarningBrush"] = (Rgb(0xFF, 0xD6, 0x0A), Rgb(0xFF, 0x9F, 0x0A)),
            ["AddedBrush"] = (Rgb(0x30, 0xD1, 0x58), Rgb(0x24, 0x8A, 0x3D)),
            ["AddedBackgroundBrush"] = (Rgb(0x1E, 0x3A, 0x27), Rgb(0xE3, 0xF5, 0xE8)),
            ["RemovedBackgroundBrush"] = (Rgb(0x45, 0x22, 0x22), Rgb(0xFD, 0xE7, 0xE6)),
            ["MovedBackgroundBrush"] = (Rgb(0x40, 0x38, 0x14), Rgb(0xFF, 0xF4, 0xD6)),
            // Find in deck: matched words (highlighter yellow, dark text) and the outline of the current card.
            ["FindHighlightBrush"] = (Rgb(0xFF, 0xD6, 0x0A), Rgb(0xFF, 0xE0, 0x4D)),
            ["FindHighlightForegroundBrush"] = (Rgb(0x1D, 0x1D, 0x1F), Rgb(0x1D, 0x1D, 0x1F)),
            ["FindCurrentBrush"] = (Rgb(0xFF, 0x9F, 0x0A), Rgb(0xFF, 0x95, 0x00)),
            // The card locked in the preview: system selection blue, readable over any deck identity.
            ["SelectedBrush"] = (Rgb(0x0A, 0x84, 0xFF), Rgb(0x00, 0x7A, 0xFF)),
            ["SelectedBackgroundBrush"] = (Rgb(0x0B, 0x3A, 0x66), Rgb(0xCF, 0xE3, 0xFF)),
            ["OverlayBackdropBrush"] = (Color.FromArgb(0x8C, 0x00, 0x00, 0x00), Color.FromArgb(0x59, 0x00, 0x00, 0x00)),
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
