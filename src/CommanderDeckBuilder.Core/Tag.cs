namespace CommanderDeckBuilder.Core;

/// <summary>
/// Visibility scope of a custom card tag.
/// </summary>
public enum TagScope
{
    /// <summary>
    /// Deck-scoped tag, written with the <c>#</c> prefix.
    /// </summary>
    Local,

    /// <summary>
    /// Tag suggested in every deck, written with the <c>#!</c> prefix.
    /// </summary>
    Global
}

/// <summary>
/// A parsed, normalized custom card tag.
/// </summary>
public readonly record struct Tag
{
    private const string LocalPrefix = "#";
    private const string GlobalPrefix = "#!";
    private const string MissingNameError = "Custom tags must include a name.";

    private Tag(TagScope scope, string name)
    {
        Scope = scope;
        Name = name;
    }

    /// <summary>
    /// The tag's visibility scope.
    /// </summary>
    public TagScope Scope { get; }

    /// <summary>
    /// The normalized tag name, without prefix.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// The canonical tag text, prefix included.
    /// </summary>
    public string Value => PrefixOf(Scope) + Name;

    /// <summary>
    /// Parses raw tag text into a normalized tag.
    /// </summary>
    /// <param name="raw">The raw tag text.</param>
    /// <returns>The parsed tag.</returns>
    public static Tag Parse(string raw)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(raw);

        return TryParse(raw, out var tag, out var error)
            ? tag
            : throw new ArgumentException(error, nameof(raw));
    }

    /// <summary>
    /// Parses raw tag text, reporting why it is not a valid tag instead of throwing.
    /// </summary>
    /// <param name="raw">The raw tag text.</param>
    /// <param name="tag">The parsed tag when valid.</param>
    /// <param name="error">The reason the text is not a valid tag, or null.</param>
    /// <returns>True when the text is a valid tag.</returns>
    public static bool TryParse(string? raw, out Tag tag, out string? error)
    {
        tag = default;
        var text = Normalize(raw);
        if (text.Length == 0)
        {
            error = MissingNameError;
            return false;
        }

        if (!text.StartsWith(LocalPrefix, StringComparison.Ordinal))
        {
            error = "Custom tags must start with '#' or '#!'.";
            return false;
        }

        var scope = text.StartsWith(GlobalPrefix, StringComparison.Ordinal) ? TagScope.Global : TagScope.Local;
        var name = text[PrefixOf(scope).Length..];
        if (name.Length == 0)
        {
            error = MissingNameError;
            return false;
        }

        tag = new Tag(scope, name);
        error = null;
        return true;
    }

    /// <summary>
    /// Tells whether this tag supersedes another one on the same card entry.
    /// </summary>
    /// <param name="other">The tag that may be shadowed.</param>
    /// <returns><c>true</c> when <paramref name="other"/> must give way to this tag.</returns>
    public bool Shadows(Tag other) =>
        Scope == TagScope.Global
        && other.Scope == TagScope.Local
        && string.Equals(Name, other.Name, StringComparison.Ordinal);

    private static string PrefixOf(TagScope scope) =>
        scope == TagScope.Global ? GlobalPrefix : LocalPrefix;

    /// <summary>
    /// Lowercases raw tag or query text and removes all whitespace, without validating it.
    /// </summary>
    /// <param name="text">The raw text, possibly null or whitespace.</param>
    /// <returns>The normalized text, or an empty string when the input is blank.</returns>
    internal static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        return string.Concat(
            text.ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
