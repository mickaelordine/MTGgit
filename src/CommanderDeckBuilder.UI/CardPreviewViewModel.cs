using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.UI;

/// \brief The left preview panel: shows the image of the card under the mouse (search result or deck entry).
public sealed partial class CardPreviewViewModel : ObservableObject
{
    private readonly IImageCacheService _imageCacheService;
    private readonly IPrintingService _printingService;
    private long _artworkRefreshVersion;
    private CardPrinting? _shownPrinting;

    /// <summary>
    /// Creates the card preview view model.
    /// </summary>
    /// <param name="imageCacheService">The local artwork cache service.</param>
    /// <param name="printingService">The printing catalog, used to find the image of a hovered card.</param>
    public CardPreviewViewModel(IImageCacheService imageCacheService, IPrintingService printingService)
    {
        ArgumentNullException.ThrowIfNull(imageCacheService);
        ArgumentNullException.ThrowIfNull(printingService);
        _imageCacheService = imageCacheService;
        _printingService = printingService;
    }

    /// <summary>
    /// Gets the Scryfall identifier of the currently selected printing.
    /// </summary>
    [ObservableProperty]
    private Guid? _selectedPrintingScryfallId;

    /// <summary>
    /// Gets the CDN URI of the currently selected printing.
    /// </summary>
    [ObservableProperty]
    private Uri? _selectedPrintingImageUri;

    /// \brief Gets the price of the shown printing ("€1.20 · $1.50", "No price"), or null before a card is shown.
    [ObservableProperty]
    private string? _priceText;

    /// \brief Gets whether the shown card is double-faced (the flip button shows).
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FlipCommand))]
    private bool _hasBackFace;

    /// \brief Gets whether the back face of a double-faced card is shown.
    [ObservableProperty]
    private bool _isShowingBack;

    /// <summary>
    /// Gets the local cached artwork path for the selected printing.
    /// </summary>
    [ObservableProperty]
    private string? _selectedPrintingImagePath;

    /// <summary>
    /// Refreshes artwork after a deck entry changes its selected printing.
    /// </summary>
    /// <param name="scryfallId">The newly selected printing identifier.</param>
    /// <param name="imageUri">The new Scryfall CDN image URI.</param>
    /// <param name="cancellationToken">The cancellation token for cache lookup.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    public async Task RefreshArtworkAsync(
        Guid scryfallId,
        Uri imageUri,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(imageUri);
        IsShowingBack = false;
        SelectedPrintingScryfallId = scryfallId;
        SelectedPrintingImageUri = imageUri;
        SelectedPrintingImagePath = null;
        var refreshVersion = ++_artworkRefreshVersion;
        var imagePath = await _imageCacheService.GetImagePathAsync(
            scryfallId,
            imageUri,
            cancellationToken);
        if (refreshVersion == _artworkRefreshVersion)
        {
            SelectedPrintingImagePath = imagePath;
        }
    }

    /// \brief Shows the latest printing of a hovered search result.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ShowSearchResultAsync(CardSearchResult? card) =>
        ShowAsync(card?.OracleId, printings => printings.FirstOrDefault());

    /// \brief Shows the selected printing of a hovered deck entry.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ShowEntryAsync(DeckCardEntry? entry) => entry is null
        ? Task.CompletedTask
        : ShowAsync(entry.OracleId, printings => printings.FirstOrDefault(printing => printing.IsSelectedPrintingOf(entry)));

    private async Task ShowAsync(string? oracleId, Func<IReadOnlyList<CardPrinting>, CardPrinting?> pick)
    {
        if (!Guid.TryParse(oracleId, out var id))
        {
            return;
        }

        var version = ++_artworkRefreshVersion;
        var printing = pick(await _printingService.GetPrintingsForCardAsync(id));
        if (version != _artworkRefreshVersion)
        {
            return;
        }

        PriceText = printing is null ? null : PriceFormat.Card(printing.Price);
        _shownPrinting = printing;
        HasBackFace = HasBackPicture(printing, out _);
        if (!PrintingImages.TryGetImageUri(printing, out var imageUri))
        {
            SelectedPrintingScryfallId = printing?.ScryfallId;
            SelectedPrintingImageUri = null;
            SelectedPrintingImagePath = null;
            return;
        }

        try
        {
            await RefreshArtworkAsync(printing!.ScryfallId, imageUri);
        }
        catch (Exception exception) when (PrintingImages.IsMissingPicture(exception))
        {
            // The preview stays empty (RefreshArtworkAsync cleared it); hovering must never crash the editor.
        }
    }

    /// \brief Turns a double-faced card over: back face, then front face again.
    [RelayCommand(CanExecute = nameof(HasBackFace), AllowConcurrentExecutions = true)]
    private async Task FlipAsync()
    {
        if (_shownPrinting is not { } printing || !HasBackPicture(printing, out var backUri))
        {
            return;
        }

        IsShowingBack = !IsShowingBack;
        SelectedPrintingImagePath = null;
        var version = ++_artworkRefreshVersion;
        try
        {
            string? path = IsShowingBack
                ? await _imageCacheService.GetBackImagePathAsync(printing.ScryfallId, backUri)
                : PrintingImages.TryGetImageUri(printing, out var frontUri)
                    ? await _imageCacheService.GetImagePathAsync(printing.ScryfallId, frontUri)
                    : null;
            if (version == _artworkRefreshVersion)
            {
                SelectedPrintingImagePath = path;
            }
        }
        catch (Exception exception) when (PrintingImages.IsMissingPicture(exception))
        {
            // The preview stays empty; flipping must never crash the editor.
        }
    }

    private static bool HasBackPicture(CardPrinting? printing, out Uri backUri)
    {
        backUri = null!;
        return Uri.TryCreate(printing?.BackImageUriNormal, UriKind.Absolute, out backUri!);
    }
}
