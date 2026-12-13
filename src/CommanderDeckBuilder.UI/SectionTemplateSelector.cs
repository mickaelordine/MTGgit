using System.Windows;
using System.Windows.Controls;

namespace CommanderDeckBuilder.UI;

/// \brief Picks the content of a switcher section: the cards of a zone tab, or the Info section.
public sealed class SectionTemplateSelector : DataTemplateSelector
{
    /// \brief Gets or sets the template of a zone tab (DeckListViewModel).
    public DataTemplate? ZoneTemplate { get; set; }

    /// \brief Gets or sets the template of the Info section (DeckInfoViewModel).
    public DataTemplate? InfoTemplate { get; set; }

    /// <inheritdoc />
    public override DataTemplate? SelectTemplate(object item, DependencyObject container) =>
        item is DeckInfoViewModel ? InfoTemplate : ZoneTemplate;
}
