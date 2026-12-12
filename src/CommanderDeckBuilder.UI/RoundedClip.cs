using System.Windows;
using System.Windows.Media;

namespace CommanderDeckBuilder.UI;

/// \brief Rounds the corners of an element (e.g. a card picture) by clipping it; the clip follows the element's size.
/// \details Usage: `local:RoundedClip.CornerRadius="12"`.
public static class RoundedClip
{
    /// \brief The corner radius, in device-independent pixels (0 = no clip).
    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.RegisterAttached(
        "CornerRadius",
        typeof(double),
        typeof(RoundedClip),
        new PropertyMetadata(0d, OnCornerRadiusChanged));

    /// \brief Gets the corner radius of an element.
    public static double GetCornerRadius(DependencyObject element) => (double)element.GetValue(CornerRadiusProperty);

    /// \brief Sets the corner radius of an element.
    public static void SetCornerRadius(DependencyObject element, double value) => element.SetValue(CornerRadiusProperty, value);

    /// \brief Clips the element to a rounded rectangle of its current size.
    /// \param element The element.
    public static void Update(FrameworkElement element)
    {
        ArgumentNullException.ThrowIfNull(element);
        var radius = GetCornerRadius(element);
        element.Clip = radius <= 0
            ? null
            : new RectangleGeometry(new Rect(0, 0, element.ActualWidth, element.ActualHeight), radius, radius);
    }

    private static void OnCornerRadiusChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not FrameworkElement framework)
        {
            return;
        }

        framework.SizeChanged -= OnSizeChanged;
        framework.SizeChanged += OnSizeChanged;
        Update(framework);
    }

    private static void OnSizeChanged(object sender, SizeChangedEventArgs e) => Update((FrameworkElement)sender);
}
