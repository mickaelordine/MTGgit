using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

public sealed class RecentTagsTests
{
    private static readonly Guid DeckA = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
    private static readonly Guid DeckB = Guid.Parse("00000000-0000-0000-0000-0000000000b1");
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void GlobalTagsComeFromEveryDeckLocalTagsOnlyFromTheirOwn()
    {
        TagUsage[] usages = [new("#ramp", DeckA, Start), new("#!staple", DeckA, Start.AddMinutes(1))];

        Assert.Equal(["#!staple"], RecentTags.For(usages, DeckB));
        Assert.Equal(["#!staple", "#ramp"], RecentTags.For(usages, DeckA));
    }

    [Fact]
    public void TheMostRecentlyUsedTagComesFirstAndEachTagAppearsOnce()
    {
        TagUsage[] usages =
        [
            new("#!staple", DeckA, Start),
            new("#ramp", DeckA, Start.AddMinutes(1)),
            new("#!staple", DeckB, Start.AddMinutes(2)),
        ];

        Assert.Equal(["#!staple", "#ramp"], RecentTags.For(usages, DeckA));
    }

    [Fact]
    public void OnlyTheTenMostRecentTagsAreOffered()
    {
        var usages = Enumerable.Range(0, 12).Select(i => new TagUsage($"#tag{i:00}", DeckA, Start.AddMinutes(i)));

        var recent = RecentTags.For(usages, DeckA);

        Assert.Equal(RecentTags.Limit, recent.Count);
        Assert.Equal("#tag11", recent[0]);
        Assert.Equal("#tag02", recent[^1]);
    }

    [Fact]
    public void TagsUsedAtTheSameMomentAreOrderedByName()
    {
        TagUsage[] usages = [new("#ramp", DeckA, Start), new("#draw", DeckA, Start)];

        Assert.Equal(["#draw", "#ramp"], RecentTags.For(usages, DeckA));
    }

    [Fact]
    public void AUsageIsRecordedWithTheNormalizedTag()
    {
        Assert.Equal("#manarock", new TagUsage("  #Mana Rock ", DeckA, Start).Tag);
        Assert.Throws<ArgumentException>(() => new TagUsage("ramp", DeckA, Start));
    }
}
