using CommanderDeckBuilder.Data;

namespace CommanderDeckBuilder.Tests;

/// \brief Tag colors survive a restart of the app (round 5, R3).
public sealed class SqliteTagColorStoreTests
{
    [Fact]
    public async Task SavedColorsAreReadBackByANewStore()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();

        await new SqliteTagColorStore(fixture.Paths).SaveAsync("#ramp", "#E8710A");
        await new SqliteTagColorStore(fixture.Paths).SaveAsync("#!staple", "#1A73E8");

        var colors = await new SqliteTagColorStore(fixture.Paths).LoadAsync();
        Assert.Equal([("#!staple", "#1A73E8"), ("#ramp", "#E8710A")], colors.Select(pair => (pair.Key, pair.Value)).OrderBy(pair => pair.Key, StringComparer.Ordinal));
    }

    [Fact]
    public async Task ATagKeepsItsFirstColor()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var store = new SqliteTagColorStore(fixture.Paths);

        await store.SaveAsync("#ramp", "#E8710A");
        await store.SaveAsync("#ramp", "#1A73E8");

        Assert.Equal("#E8710A", (await store.LoadAsync())["#ramp"]);
    }
}
