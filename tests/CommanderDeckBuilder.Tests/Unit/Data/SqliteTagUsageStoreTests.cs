using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;

namespace CommanderDeckBuilder.Tests;

public sealed class SqliteTagUsageStoreTests
{
    private static readonly Guid DeckA = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
    private static readonly Guid DeckB = Guid.Parse("00000000-0000-0000-0000-0000000000b1");
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task RecordedUsesAreListedBack()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var store = new SqliteTagUsageStore(fixture.Paths);

        await store.RecordAsync(new TagUsage("#ramp", DeckA, Start));
        await store.RecordAsync(new TagUsage("#!staple", DeckB, Start.AddMinutes(1)));

        var usages = await new SqliteTagUsageStore(fixture.Paths).ListAsync();
        Assert.Equal(
            [("#!staple", DeckB, Start.AddMinutes(1)), ("#ramp", DeckA, Start)],
            usages.Select(usage => (usage.Tag, usage.DeckId, usage.UsedAt)).OrderBy(usage => usage.Tag, StringComparer.Ordinal));
    }

    [Fact]
    public async Task UsingATagAgainInTheSameDeckKeepsOnlyTheLatestUse()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var store = new SqliteTagUsageStore(fixture.Paths);

        await store.RecordAsync(new TagUsage("#ramp", DeckA, Start));
        await store.RecordAsync(new TagUsage("#ramp", DeckA, Start.AddHours(1)));

        var usage = Assert.Single(await store.ListAsync());
        Assert.Equal(Start.AddHours(1), usage.UsedAt);
    }

    [Fact]
    public async Task AnOlderUseRecordedLateDoesNotHideTheLatestOne()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var store = new SqliteTagUsageStore(fixture.Paths);

        await store.RecordAsync(new TagUsage("#ramp", DeckA, Start.AddHours(1)));
        await store.RecordAsync(new TagUsage("#ramp", DeckA, Start));

        Assert.Equal(Start.AddHours(1), Assert.Single(await store.ListAsync()).UsedAt);
    }
}
