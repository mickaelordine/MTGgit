using System.Windows;
using System.Windows.Media;

namespace CommanderDeckBuilder.UI;

/// \brief Looks up the parents of an element (used to tell where a click landed).
internal static class ElementTree
{
    /// \brief Gets whether an element or one of its parents (visual, else logical, e.g. a Run in a TextBlock) matches.
    /// \param element The element the search starts from.
    /// \param match The condition.
    /// \return True when one of them matches.
    public static bool IsWithin(DependencyObject? element, Func<DependencyObject, bool> match)
    {
        for (var current = element; current is not null;
             current = current is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(current) : LogicalTreeHelper.GetParent(current))
        {
            if (match(current))
            {
                return true;
            }
        }

        return false;
    }
}
