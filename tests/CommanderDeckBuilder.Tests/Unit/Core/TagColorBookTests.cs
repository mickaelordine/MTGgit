using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Every tag gets its own color the first time it is shown and keeps it from then on (round 5, R3).
public sealed class TagColorBookTests
{
    [Fact]
    public async Task NewTagsTakeTheUnusedPaletteColorsInOrder()
    {
        var store = new InMemoryTagColorStore();

        var colors = await new TagColorBook(store).ColorsForAsync(["#ramp", "#draw"]);

        Assert.Equal(TagPalette.Colors[0], colors["#ramp"]);
        Assert.Equal(TagPalette.Colors[1], colors["#draw"]);
        Assert.Equal(colors, store.Saved);
    }

    [Fact]
    public async Task AStoredColorIsKeptAndNotSavedAgain()
    {
        var store = new InMemoryTagColorStore { Saved = { ["#ramp"] = TagPalette.Colors[5] } };

        var colors = await new TagColorBook(store).ColorsForAsync(["#ramp", "#draw"]);

        Assert.Equal(TagPalette.Colors[5], colors["#ramp"]);
        Assert.Equal(TagPalette.Colors[0], colors["#draw"]);
        Assert.Equal(1, store.SaveCalls);
    }

    [Fact]
    public async Task WhenEveryColorIsTakenTheLeastUsedOneIsReused()
    {
        var store = new InMemoryTagColorStore();
        foreach (var (color, i) in TagPalette.Colors.Select((color, i) => (color, i)))
        {
            store.Saved[$"#tag{i}"] = color;
        }

        store.Saved["#extra"] = TagPalette.Colors[0];

        var colors = await new TagColorBook(store).ColorsForAsync(["#new"]);

        Assert.Equal(TagPalette.Colors[1], colors["#new"]);
    }

    [Fact]
    public async Task TheBookOnlyAnswersForTheTagsAskedAndReadsTheStoreOnce()
    {
        var store = new InMemoryTagColorStore { Saved = { ["#other"] = TagPalette.Colors[0] } };
        var book = new TagColorBook(store);

        await book.ColorsForAsync(["#ramp"]);
        var colors = await book.ColorsForAsync(["#ramp"]);

        Assert.Equal(["#ramp"], colors.Keys);
        Assert.Equal(TagPalette.Colors[1], colors["#ramp"]);
        Assert.Equal(1, store.LoadCalls);
    }

    [Fact]
    public void ThePaletteHasTwelveDistinctColors()
    {
        Assert.Equal(12, TagPalette.Colors.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(TagPalette.Colors, color => Assert.Matches("^#[0-9A-F]{6}$", color));
    }
}

/// \brief Tag color store fake: a dictionary, counting reads and writes.
internal sealed class InMemoryTagColorStore : ITagColorStore
{
    public Dictionary<string, string> Saved { get; } = new(StringComparer.Ordinal);

    public int LoadCalls { get; private set; }

    public int SaveCalls { get; private set; }

    public Exception? FailSaves { get; set; }

    public Task<IReadOnlyDictionary<string, string>> LoadAsync(CancellationToken cancellationToken = default)
    {
        LoadCalls++;
        return Task.FromResult<IReadOnlyDictionary<string, string>>(new Dictionary<string, string>(Saved));
    }

    public Task SaveAsync(string tag, string color, CancellationToken cancellationToken = default)
    {
        if (FailSaves is not null)
        {
            return Task.FromException(FailSaves);
        }

        SaveCalls++;
        Saved[tag] = color;
        return Task.CompletedTask;
    }
}
