namespace CommanderDeckBuilder.Core;

/// <summary>
/// Provides local caching for Scryfall card artwork.
/// </summary>
public interface IImageCacheService
{
    /// <summary>
    /// Returns the local path for a card image, downloading it when absent.
    /// </summary>
    /// <param name="scryfallId">The Scryfall printing identifier.</param>
    /// <param name="imageUri">The Scryfall CDN image URI.</param>
    /// <param name="cancellationToken">The cancellation token for the download.</param>
    /// <returns>The local cached image path.</returns>
    Task<string> GetImagePathAsync(
        Guid scryfallId,
        Uri imageUri,
        CancellationToken cancellationToken = default);

    /// \brief Returns the local path for the back face of a double-faced card, downloading it when absent.
    /// \param scryfallId The Scryfall printing identifier.
    /// \param imageUri The Scryfall CDN image URI of the back face.
    /// \param cancellationToken The cancellation token for the download.
    /// \return The local cached image path (kept apart from the front face).
    Task<string> GetBackImagePathAsync(
        Guid scryfallId,
        Uri imageUri,
        CancellationToken cancellationToken = default);
}
