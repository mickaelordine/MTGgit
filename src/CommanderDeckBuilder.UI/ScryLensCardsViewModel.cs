using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CommanderDeckBuilder.UI;

/// \brief The ScryLens section: the cards similar to a chosen one, those ScryLens's model finds right for the deck first.
public sealed partial class ScryLensCardsViewModel : CardSuggestionsViewModel
{
    private readonly IScryLensService _scryLens;

    /// \brief Creates the ScryLens section.
    /// \param session The open-deck session.
    /// \param scryLens The ScryLens model.
    /// \param printings The printing catalog, used to pick the printing of an added card.
    public ScryLensCardsViewModel(DeckSession session, IScryLensService scryLens, IPrintingService printings)
        : base(session, printings)
    {
        ArgumentNullException.ThrowIfNull(scryLens);
        _scryLens = scryLens;
    }

    /// <inheritdoc />
    public override string Name => "ScryLens";

    /// <inheritdoc />
    public override string Title => "ScryLens by Herz: similar cards that fit this deck";

    /// \brief Gets the name of the card whose similar cards are shown.
    [ObservableProperty]
    private string? _sourceName;

    /// \brief Shows the cards for a card of the deck.
    /// \param entry The chosen card.
    public Task ShowAsync(DeckCardEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (Session.Deck is not { } deck)
        {
            return Task.CompletedTask;
        }

        Clear();
        SourceName = entry.CardName;
        var request = ScryLensRequest.For(deck, Session.EffectiveColorIdentity) with { SimilarToOracleId = entry.OracleId };
        return SearchAsync(() => _scryLens.RecommendAsync(request), $"ScryLens does not know {entry.CardName}.", "ScryLens found no card for this deck.");
    }
}
