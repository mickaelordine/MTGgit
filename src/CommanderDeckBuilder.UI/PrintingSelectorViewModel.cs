using System.Collections.ObjectModel;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CommanderDeckBuilder.UI;

/// \brief The printing selector modal: the printings of a card with a price (plus the current one), with image and price,
/// the current one preselected; when no printing has a price, all of them.
public sealed partial class PrintingSelectorViewModel : ObservableObject
{
    private readonly IPrintingService _printings;
    private readonly IImageCacheService _images;

    /// \brief Creates the selector.
    /// \param printings The printing catalog.
    /// \param images The image cache providing the previews.
    public PrintingSelectorViewModel(IPrintingService printings, IImageCacheService images)
    {
        ArgumentNullException.ThrowIfNull(printings);
        ArgumentNullException.ThrowIfNull(images);
        _printings = printings;
        _images = images;
    }

    /// \brief Gets the name of the card whose printings are listed.
    public string CardName { get; private set; } = string.Empty;

    /// \brief Gets the printings offered, newest first.
    public ObservableCollection<PrintingOption> Options { get; } = [];

    /// \brief Gets or sets the printing the user picked (preselected: the entry's current one).
    [ObservableProperty]
    private PrintingOption? _selectedOption;

    /// \brief Gets the task loading the option images; completes when every image is resolved or failed.
    public Task ImagesLoaded { get; private set; } = Task.CompletedTask;

    /// \brief Loads the printings of an entry's card and starts loading their images.
    /// \param entry The deck entry whose printing may change.
    public async Task LoadAsync(DeckCardEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        CardName = entry.CardName;
        Options.Clear();
        var printings = Guid.TryParse(entry.OracleId, out var oracleId)
            ? await _printings.GetPrintingsForCardAsync(oracleId)
            : [];
        var priced = printings.Where(printing => HasPrice(printing) || printing.IsSelectedPrintingOf(entry)).ToArray();
        var offered = printings.Any(HasPrice) ? priced : printings;
        foreach (var printing in offered)
        {
            Options.Add(new PrintingOption(printing));
        }

        SelectedOption = Options.FirstOrDefault(option => option.Printing.IsSelectedPrintingOf(entry));
        ImagesLoaded = LoadImagesAsync();
    }

    private static bool HasPrice(CardPrinting printing) => printing.Price.Eur is not null || printing.Price.Usd is not null;

    private async Task LoadImagesAsync()
    {
        foreach (var option in Options.ToArray())
        {
            if (!PrintingImages.TryGetImageUri(option.Printing, out var uri))
            {
                continue;
            }

            try
            {
                option.ImagePath = await _images.GetImagePathAsync(option.Printing.ScryfallId, uri);
            }
            catch (Exception exception) when (PrintingImages.IsMissingPicture(exception))
            {
                // The option stays without picture; the others keep loading.
            }
        }
    }
}

/// \brief One printing in the selector, with its cached image once loaded.
public sealed partial class PrintingOption : ObservableObject
{
    /// \brief Creates the option.
    /// \param printing The printing it represents.
    public PrintingOption(CardPrinting printing)
    {
        ArgumentNullException.ThrowIfNull(printing);
        Printing = printing;
    }

    /// \brief Gets the printing.
    public CardPrinting Printing { get; }

    /// \brief Gets a short label: set code, collector number, set name and year.
    public string Label =>
        $"{Printing.SetCode.ToUpperInvariant()} #{Printing.CollectorNumber} · {Printing.SetName}"
        + (Printing.ReleasedAt is { } released ? $" ({released.Year})" : string.Empty);

    /// \brief Gets the price of the printing ("€1.20 · $1.50", "No price").
    public string PriceText => PriceFormat.Card(Printing.Price);

    /// \brief Gets the local path of the printing image, or null while loading / when unavailable.
    [ObservableProperty]
    private string? _imagePath;
}
