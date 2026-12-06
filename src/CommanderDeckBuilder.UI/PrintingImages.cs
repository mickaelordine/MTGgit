using System.IO;
using System.Net.Http;
using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.UI;

/// \brief How the UI resolves and degrades printing images: shared by the hover preview and the printing selector.
internal static class PrintingImages
{
    /// \brief Gets the CDN image URI of a printing.
    /// \param printing The printing, or null.
    /// \param imageUri The absolute image URI when available.
    /// \return False when the printing has no usable image.
    public static bool TryGetImageUri(CardPrinting? printing, out Uri imageUri)
    {
        imageUri = null!;
        return Uri.TryCreate(printing?.ImageUriNormal, UriKind.Absolute, out imageUri!);
    }

    /// \brief Determines whether an image download failure simply means "no picture" (network, disk, cancellation).
    /// \param exception The failure.
    /// \return True when the UI should show no picture instead of failing.
    public static bool IsMissingPicture(Exception exception) =>
        exception is HttpRequestException or IOException or OperationCanceledException;

    /// \brief Determines whether a printing is the one an entry currently uses.
    /// \param entry The deck entry.
    /// \param printing The printing.
    /// \return True when the entry's selected printing is this printing.
    public static bool IsSelectedPrintingOf(this CardPrinting printing, DeckCardEntry entry) =>
        printing.ScryfallId.ToString("D") == entry.SelectedPrintingScryfallId;
}
