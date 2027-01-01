namespace CommanderDeckBuilder.Data;

/// \brief Data the app keeps besides the card catalog, brought up to date in the background after the catalog.
public interface IBackgroundDownload
{
    /// \brief Gets what is downloaded, as shown in the footer ("Scryfall tags").
    string Name { get; }

    /// \brief Downloads the data when it is missing or old.
    /// \param cancellationToken Cancels the download.
    Task DownloadAsync(CancellationToken cancellationToken = default);
}
