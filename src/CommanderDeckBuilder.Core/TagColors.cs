namespace CommanderDeckBuilder.Core;

/// \brief The colors a tag can get: mid tones that read on both the dark and the light base theme (as dots, not text).
public static class TagPalette
{
    /// \brief Gets the palette, in assignment order ("#RRGGBB").
    public static IReadOnlyList<string> Colors { get; } =
    [
        "#E8710A", "#1A73E8", "#D93025", "#188038", "#9334E6", "#E52592",
        "#12B5CB", "#F9AB00", "#8D6E63", "#00897B", "#7CB342", "#3949AB",
    ];

    /// \brief Picks the color for a new tag: the least used one, the first of the palette on a tie.
    /// \param used The colors of the tags that already have one.
    /// \return A palette color.
    public static string Next(IEnumerable<string> used)
    {
        ArgumentNullException.ThrowIfNull(used);
        var uses = used.GroupBy(color => color, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
        return Colors.MinBy(color => uses.GetValueOrDefault(color))!;
    }
}

/// \brief Where the tag colors are kept between sessions.
public interface ITagColorStore
{
    /// \brief Reads every stored tag color.
    /// \param cancellationToken Cancels the read.
    /// \return Tag (normalized) to color.
    Task<IReadOnlyDictionary<string, string>> LoadAsync(CancellationToken cancellationToken = default);

    /// \brief Stores the color of a tag; a tag that already has one keeps it.
    /// \param tag The normalized tag.
    /// \param color The color ("#RRGGBB").
    /// \param cancellationToken Cancels the write.
    Task SaveAsync(string tag, string color, CancellationToken cancellationToken = default);
}

/// \brief Gives every tag its own color the first time it is shown and keeps it from then on.
public sealed class TagColorBook
{
    private readonly ITagColorStore _store;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private Dictionary<string, string>? _colors;

    /// \brief Creates the book over its store (read once, on first use).
    /// \param store The tag color store.
    public TagColorBook(ITagColorStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    /// \brief Forgets the colors read so far: the next use reads the store again (the library was restored).
    public async Task ReloadAsync()
    {
        await _gate.WaitAsync();
        _colors = null;
        _gate.Release();
    }

    /// \brief Gets the colors of some tags, giving a palette color to (and storing) the tags that have none yet.
    /// \param tags The normalized tags.
    /// \param cancellationToken Cancels the store access.
    /// \return Tag to color, for the tags asked only.
    public async Task<IReadOnlyDictionary<string, string>> ColorsForAsync(IEnumerable<string> tags, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tags);
        var wanted = tags.Distinct(StringComparer.Ordinal).ToArray();
        await _gate.WaitAsync(cancellationToken);
        try
        {
            _colors ??= new Dictionary<string, string>(await _store.LoadAsync(cancellationToken), StringComparer.Ordinal);
            foreach (var tag in wanted.Where(tag => !_colors.ContainsKey(tag)))
            {
                var color = TagPalette.Next(_colors.Values);
                await _store.SaveAsync(tag, color, cancellationToken);
                _colors[tag] = color;
            }

            return wanted.ToDictionary(tag => tag, tag => _colors[tag], StringComparer.Ordinal);
        }
        finally
        {
            _gate.Release();
        }
    }
}
