using CommunityToolkit.Mvvm.ComponentModel;

namespace CommanderDeckBuilder.UI;

/// \brief Application settings shown in the footer: for now the dark/light base theme.
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly IBaseThemeService _baseTheme;

    /// \brief Creates the settings over the base theme service.
    /// \param baseTheme The base theme service.
    public SettingsViewModel(IBaseThemeService baseTheme)
    {
        ArgumentNullException.ThrowIfNull(baseTheme);
        _baseTheme = baseTheme;
        _isLightTheme = baseTheme.Current == BaseTheme.Light;
    }

    /// \brief Gets or sets whether the light base theme is used (dark otherwise).
    [ObservableProperty]
    private bool _isLightTheme;

    partial void OnIsLightThemeChanged(bool value) => _baseTheme.Apply(value ? BaseTheme.Light : BaseTheme.Dark);
}
