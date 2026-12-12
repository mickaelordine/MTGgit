using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Which release notes the "What's new" banner shows after an update (round 11, R1).
public sealed class WhatsNewTests
{
    private static readonly ReleaseNote[] Notes =
    [
        new("0.1.5", ["Five"]),
        new("0.1.4", ["Four"]),
        new("0.1.3", ["Three"]),
        new("0.1.2", ["Two"]),
    ];

    [Fact]
    public void AnUpdateShowsEveryReleaseSinceTheLastSeenOneNewestFirst()
    {
        var shown = WhatsNew.ToShow(Notes, lastSeenVersion: "0.1.2", currentVersion: "0.1.4");

        Assert.Equal(["0.1.4", "0.1.3"], shown.Select(note => note.Version));
    }

    [Theory]
    [InlineData("0.1.4", "0.1.4")]
    [InlineData("0.1.4", "0.1.3")] // went back to an older release
    public void NothingNewShowsNothing(string lastSeen, string current)
    {
        Assert.Empty(WhatsNew.ToShow(Notes, lastSeen, current));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("garbage")]
    public void WithoutAKnownLastSeenVersionTheNewestNotesUpToTheCurrentVersionShow(string? lastSeen)
    {
        var shown = WhatsNew.ToShow(Notes, lastSeen, "0.2.0");

        Assert.Equal(["0.1.5"], shown.Select(note => note.Version));
    }

    [Fact]
    public void VersionsCompareAsNumbersAndIgnoreAPreReleaseSuffix()
    {
        ReleaseNote[] notes = [new("0.1.10", ["Ten"]), new("0.1.9", ["Nine"]), new("not a version", ["?"])];

        var shown = WhatsNew.ToShow(notes, "0.1.8", "0.1.10-beta");

        Assert.Equal(["0.1.10", "0.1.9"], shown.Select(note => note.Version));
    }

    [Fact]
    public void AnUnreadableCurrentVersionShowsNothing()
    {
        Assert.Empty(WhatsNew.ToShow(Notes, "0.1.2", "dev"));
    }
}
