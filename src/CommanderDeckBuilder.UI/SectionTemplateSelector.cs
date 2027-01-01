using System.Windows;
using System.Windows.Controls;

namespace CommanderDeckBuilder.UI;

/// \brief Picks the content of a switcher section: the cards of a zone tab, or one of the other sections.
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

    /// \brief Gets or sets the template of the ScryLens section (ScryLensCardsViewModel).
    public DataTemplate? ScryLensTemplate { get; set; }

    /// \brief Gets or sets the template of the Suggested section (SuggestedCardsViewModel).
    public DataTemplate? SuggestedTemplate { get; set; }

    /// \brief Gets or sets the template of the Analysis section (DeckAnalysisViewModel).
    public DataTemplate? AnalysisTemplate { get; set; }

    /// <inheritdoc />
    public override DataTemplate? SelectTemplate(object item, DependencyObject container) => item switch
    {
        DeckInfoViewModel => InfoTemplate,
        DeckNotesViewModel => NotesTemplate,
        SimilarCardsViewModel => SimilarTemplate,
        ScryLensCardsViewModel => ScryLensTemplate,
        SuggestedCardsViewModel => SuggestedTemplate,
        DeckAnalysisViewModel => AnalysisTemplate,
        _ => ZoneTemplate,
    };
}
