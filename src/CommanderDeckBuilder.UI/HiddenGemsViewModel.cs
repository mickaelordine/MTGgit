using System.Collections.ObjectModel;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CommanderDeckBuilder.UI;

/// \brief One hidden gem on screen: the card, its category, the maintainer's note and the card picture.
public sealed partial class HiddenGemItem : ObservableObject
{
    /// \brief Creates the row of a gem.
    /// \param gem The gem.
    public HiddenGemItem(HiddenGem gem)
    {
        ArgumentNullException.ThrowIfNull(gem);
        Gem = gem;
    }

    /// \brief Gets the gem.
    public HiddenGem Gem { get; }

    /// \brief Gets the card name.
    public string CardName => Gem.CardName;

    /// \brief Gets the category.
    public string Category => Gem.Category;

    /// \brief Gets why the card is interesting.
    public string Note => Gem.Note;

    /// \brief Gets whether there is a note to show.
    public bool HasNote => Note.Length > 0;

    /// \brief Gets the cached card picture, or null (unknown card, offline, still loading).
    [ObservableProperty]
    private string? _imagePath;
}

/// \brief A category filter of the Hidden Gems page ("All (12)", "Card draw (3)").
public sealed partial class HiddenGemCategoryChip : ObservableObject
{
    /// \brief Creates a chip.
    /// \param name The category, or null for every category.
    /// \param label The text of the chip.
    public HiddenGemCategoryChip(string? name, string label)
    {
        Name = name;
        Label = label;
    }

    /// \brief Gets the category, or null for every category.
    public string? Name { get; }

    /// \brief Gets the text of the chip.
    public string Label { get; }

    /// \brief Gets whether this chip is the selected filter.
    [ObservableProperty]
    private bool _isSelected;
}

/// \brief The Hidden Gems page: the cards picked by the maintainer, shipped with the app, by category.
public sealed partial class HiddenGemsViewModel : ObservableObject
{
    private readonly IHiddenGemSource _source;
    private readonly IDeckCardCatalog _catalog;
    private readonly IImageCacheService _images;
    private IReadOnlyList<HiddenGemItem> _all = [];
    private Task? _loading;

    /// \brief Creates the page.
    /// \param source The gems shipped with the app.
    /// \param catalog Finds a gem's card (its picture) by name.
    /// \param images Caches the card pictures.
    public HiddenGemsViewModel(IHiddenGemSource source, IDeckCardCatalog catalog, IImageCacheService images)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(images);
        _source = source;
        _catalog = catalog;
        _images = images;
    }

    /// \brief Gets the category chips: "All", then every category in list order, with their gem counts.
    public ObservableCollection<HiddenGemCategoryChip> Categories { get; } = [];

    /// \brief Gets the gems of the selected category (every gem for "All").
    public ObservableCollection<HiddenGemItem> Gems { get; } = [];

    /// \brief Gets the selected chip.
    [ObservableProperty]
    private HiddenGemCategoryChip? _selectedCategory;

    /// \brief Gets whether the list has no gem at all.
    [ObservableProperty]
    private bool _isEmpty;

    /// \brief Gets why the list could not be read, or null.
    [ObservableProperty]
    private string? _errorMessage;

    /// \brief Reads the gems once (later calls return the same load), then fetches their pictures.
    public Task LoadAsync() => _loading ??= LoadOnceAsync();

    private async Task LoadOnceAsync()
    {
        HiddenGemCollection collection;
        try
        {
            collection = await _source.LoadAsync();
        }
        catch (Exception exception)
        {
            ErrorMessage = exception.Message;
            IsEmpty = true;
            return;
        }

        _all = collection.Categories.SelectMany(category => category.Gems).Select(gem => new HiddenGemItem(gem)).ToArray();
        Categories.Clear();
        Categories.Add(new HiddenGemCategoryChip(null, $"All ({collection.Count})"));
        foreach (var category in collection.Categories)
        {
            Categories.Add(new HiddenGemCategoryChip(category.Name, $"{category.Name} ({category.Gems.Count})"));
        }

        IsEmpty = collection.Count == 0;
        SelectCategory(Categories[0]);
        foreach (var item in _all)
        {
            await LoadPictureAsync(item);
        }
    }

    /// \brief Shows the gems of a category (all of them for the "All" chip).
    [RelayCommand]
    private void SelectCategory(HiddenGemCategoryChip? chip)
    {
        if (chip is null)
        {
            return;
        }

        SelectedCategory = chip;
        foreach (var each in Categories)
        {
            each.IsSelected = ReferenceEquals(each, chip);
        }

        Gems.Clear();
        foreach (var item in _all.Where(item => chip.Name is null || item.Category.Equals(chip.Name, StringComparison.OrdinalIgnoreCase)))
        {
            Gems.Add(item);
        }
    }

    /// \brief Finds the gem's card in the local catalog and caches its picture; an unknown card or no network leaves it blank.
    private async Task LoadPictureAsync(HiddenGemItem item)
    {
        try
        {
            var card = await _catalog.FindByNameAsync(item.CardName);
            if (PrintingImages.TryGetImageUri(card?.Printing, out var uri))
            {
                item.ImagePath = await _images.GetImagePathAsync(card!.Printing.ScryfallId, uri);
            }
        }
        catch (Exception exception) when (PrintingImages.IsMissingPicture(exception))
        {
            // No picture: the gem is still listed with its name and note.
        }
    }
}
