namespace CommanderDeckBuilder.Core;

/// \brief A card the maintainer finds underrated, with a short note on why.
public sealed record HiddenGem
{
    /// \brief Creates a gem; text is trimmed.
    /// \param cardName The card name (as in the catalog).
    /// \param category Its category, e.g. "Card draw".
    /// \param note Why the card is interesting, or null.
    /// \exception ArgumentException The name or the category is blank.
    public HiddenGem(string cardName, string category, string? note)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(cardName);
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        CardName = cardName.Trim();
        Category = category.Trim();
        Note = note?.Trim() ?? "";
    }

    /// \brief Gets the card name.
    public string CardName { get; }

    /// \brief Gets the category.
    public string Category { get; }

    /// \brief Gets why the card is interesting ("" when there is no note).
    public string Note { get; }
}

/// \brief One category of hidden gems and its gems, in list order.
/// \param Name The category name.
/// \param Gems The gems.
public sealed record HiddenGemCategory(string Name, IReadOnlyList<HiddenGem> Gems);

/// \brief The hidden gems shipped with the app, by category.
public sealed class HiddenGemCollection
{
    /// \brief Groups the gems: declared categories first in their order, then any other category by first appearance.
    /// \details Category names match case-insensitively; the declared spelling wins.
    /// \param categories The declared categories, in display order.
    /// \param gems The gems, in display order.
    public HiddenGemCollection(IEnumerable<string> categories, IEnumerable<HiddenGem> gems)
    {
        ArgumentNullException.ThrowIfNull(categories);
        ArgumentNullException.ThrowIfNull(gems);
        var names = new List<string>();
        foreach (var name in categories.Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name.Trim()))
        {
            if (!names.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                names.Add(name);
            }
        }

        var gemList = gems.ToArray();
        foreach (var gem in gemList.Where(gem => !names.Contains(gem.Category, StringComparer.OrdinalIgnoreCase)))
        {
            names.Add(gem.Category);
        }

        Categories = names
            .Select(name => new HiddenGemCategory(
                name,
                gemList.Where(gem => gem.Category.Equals(name, StringComparison.OrdinalIgnoreCase)).ToArray()))
            .ToArray();
        Count = gemList.Length;
    }

    /// \brief Gets a collection without gems.
    public static HiddenGemCollection Empty { get; } = new([], []);

    /// \brief Gets the categories in display order (a declared category may have no gem yet).
    public IReadOnlyList<HiddenGemCategory> Categories { get; }

    /// \brief Gets how many gems there are.
    public int Count { get; }
}

/// \brief Reads the hidden gems shipped with the app.
public interface IHiddenGemSource
{
    /// \brief Loads the gems.
    /// \param cancellationToken Cancels the read.
    /// \return The gems by category.
    Task<HiddenGemCollection> LoadAsync(CancellationToken cancellationToken = default);
}
