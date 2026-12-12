using System.Text.Json;
using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Data;

/// \brief Reads the hidden gems list (JSON, see HiddenGems/README.md).
public static class HiddenGemJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// \brief Parses the list.
    /// \param json The JSON text.
    /// \return The gems by category.
    /// \exception FormatException The text is not a valid list (bad JSON, a gem without card or category).
    public static HiddenGemCollection Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        GemFile? file;
        try
        {
            file = JsonSerializer.Deserialize<GemFile>(json, Options);
        }
        catch (JsonException exception)
        {
            throw new FormatException($"The hidden gems list is not valid JSON: {exception.Message}", exception);
        }

        var gems = new List<HiddenGem>();
        foreach (var (entry, index) in (file?.Gems ?? []).Select((entry, index) => (entry, index)))
        {
            if (string.IsNullOrWhiteSpace(entry.Card) || string.IsNullOrWhiteSpace(entry.Category))
            {
                throw new FormatException($"The hidden gems list is not valid: gem {index + 1} needs a \"card\" and a \"category\".");
            }

            gems.Add(new HiddenGem(entry.Card, entry.Category, entry.Why));
        }

        return new HiddenGemCollection(file?.Categories ?? [], gems);
    }

    private sealed record GemFile(string[]? Categories, GemEntry[]? Gems);

    private sealed record GemEntry(string? Card, string? Category, string? Why);
}

/// \brief The hidden gems compiled into the app: every release carries the list of the repository.
public sealed class EmbeddedHiddenGemSource : IHiddenGemSource
{
    /// \brief The manifest name of the embedded list.
    internal const string ResourceName = "CommanderDeckBuilder.Data.HiddenGems.hidden-gems.json";

    /// <inheritdoc />
    public async Task<HiddenGemCollection> LoadAsync(CancellationToken cancellationToken = default)
    {
        await using var stream = typeof(EmbeddedHiddenGemSource).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The hidden gems list ({ResourceName}) is missing from the app.");
        using var reader = new StreamReader(stream);
        return HiddenGemJson.Parse(await reader.ReadToEndAsync(cancellationToken));
    }
}
