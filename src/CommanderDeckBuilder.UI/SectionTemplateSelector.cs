using System.Windows;
using System.Windows.Controls;

namespace CommanderDeckBuilder.UI;

/// \brief Picks the content of a switcher section: the cards of a zone tab, the Info, Notes or Similar section.
public sealed class SectionTemplateSelector : DataTemplateSelector
{
    /// \brief Gets or sets the template of a zone tab (DeckListViewModel).
    public DataTemplate? ZoneTemplate { get; set; }

    /// \brief Gets or sets the template of the Info section (DeckInfoViewModel).
    public DataTemplate? InfoTemplate { get; set; }

    /// \brief Gets or sets the template of the Notes section (DeckNotesViewModel).
    public DataTemplate? NotesTemplate { get; set; }

    /// \brief Gets or sets the template of the Similar section (SimilarCardsViewModel).
    public DataTemplate? SimilarTemplate { get; set; }

    /// <inheritdoc />
    public override DataTemplate? SelectTemplate(object item, DependencyObject container) => item switch
    {
        DeckInfoViewModel => InfoTemplate,
        DeckNotesViewModel => NotesTemplate,
        SimilarCardsViewModel => SimilarTemplate,
        _ => ZoneTemplate,
    };
}
