namespace CommanderDeckBuilder.Core;

/// \brief A deck stored in the local library, with the metadata that lives outside the deck itself.
/// \param Id The library identifier of the deck.
/// \param Name The display name chosen by the user.
/// \param Deck The deck working state.
/// \param Record The deck's wins and losses at your table.
/// \param Notes The personal notes about the deck (plain text, empty when there are none).
public sealed record SavedDeck(Guid Id, string Name, Deck Deck, GameRecord Record = default, string Notes = "");

/// \brief One row of the deck library, enough to list a deck without loading its cards.
/// \param Id The library identifier of the deck.
/// \param Name The display name chosen by the user.
/// \param CommanderNames The primary Commander, then the secondary one when present.
/// \param Identity The deck's effective color identity.
/// \param FavoriteRank The favorite rank (1 to 5), or null when the deck is not a favorite.
/// \param FolderId The folder holding the deck, or null at the top level.
public sealed record DeckSummary(
    Guid Id,
    string Name,
    IReadOnlyList<string> CommanderNames,
    ColorIdentity Identity,
    int? FavoriteRank = null,
    Guid? FolderId = null);

/// \brief Stores decks of the local library.
public interface IDeckRepository
{
    /// \brief Creates or replaces a deck (Commanders, entries, pending-changes state).
    /// \param id The library identifier of the deck.
    /// \param name The display name of the deck.
    /// \param deck The deck working state; it is read before the method first yields.
    /// \param cancellationToken Cancels the database work.
    Task SaveAsync(Guid id, string name, Deck deck, CancellationToken cancellationToken = default);

    /// \brief Replaces the win/loss record of a deck (the deck's cards and dirty state are untouched).
    /// \param id The library identifier of the deck.
    /// \param record The new record.
    /// \param cancellationToken Cancels the database work.
    Task SaveRecordAsync(Guid id, GameRecord record, CancellationToken cancellationToken = default);

    /// \brief Replaces the personal notes of a deck (the deck's cards and dirty state are untouched, nothing is versioned).
    /// \param id The library identifier of the deck.
    /// \param notes The new notes, as typed (empty for none).
    /// \param cancellationToken Cancels the database work.
    Task SaveNotesAsync(Guid id, string notes, CancellationToken cancellationToken = default);

    /// \brief Loads a deck, rebuilding card data from the local catalog.
    /// \param id The library identifier of the deck.
    /// \param cancellationToken Cancels the database work.
    /// \return The deck, or null when no deck has this identifier.
    Task<SavedDeck?> LoadAsync(Guid id, CancellationToken cancellationToken = default);

    /// \brief Lists every tag on the cards of every deck of the library, once each.
    /// \param cancellationToken Cancels the database work.
    /// \return The tags, as stored (normalized).
    Task<IReadOnlyList<string>> ListTagsAsync(CancellationToken cancellationToken = default);

    /// \brief Lists every deck of the library.
    /// \param cancellationToken Cancels the database work.
    /// \return One summary per deck.
    Task<IReadOnlyList<DeckSummary>> ListAsync(CancellationToken cancellationToken = default);

    /// \brief Replaces the favorite ranking (decks not in it lose their star).
    /// \param ranking The new ranking.
    /// \param cancellationToken Cancels the database work.
    Task SaveFavoritesAsync(FavoriteRanking ranking, CancellationToken cancellationToken = default);

    /// \brief Lists every folder of the library.
    /// \param cancellationToken Cancels the database work.
    /// \return The folders.
    Task<IReadOnlyList<DeckFolder>> ListFoldersAsync(CancellationToken cancellationToken = default);

    /// \brief Creates or replaces a folder (name and parent).
    /// \param folder The folder.
    /// \param cancellationToken Cancels the database work.
    Task SaveFolderAsync(DeckFolder folder, CancellationToken cancellationToken = default);

    /// \brief Deletes a folder; its decks and sub-folders move to its parent.
    /// \param folderId The folder.
    /// \param cancellationToken Cancels the database work.
    Task DeleteFolderAsync(Guid folderId, CancellationToken cancellationToken = default);

    /// \brief Moves a deck into a folder.
    /// \param deckId The deck.
    /// \param folderId The destination folder, or null for the top level.
    /// \param cancellationToken Cancels the database work.
    Task MoveDeckAsync(Guid deckId, Guid? folderId, CancellationToken cancellationToken = default);

    /// \brief Deletes a deck for good: the deck, its cards and its whole version history.
    /// \param deckId The deck.
    /// \param cancellationToken Cancels the database work.
    Task DeleteDeckAsync(Guid deckId, CancellationToken cancellationToken = default);
}
