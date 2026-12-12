using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.Data;

namespace CommanderDeckBuilder.Tests;

/// \brief The release notes ship inside the app; the last version whose notes were seen is kept on disk (round 11, R1).
public sealed class ReleaseNotesSourceTests
{
    [Fact]
    public void TheJsonNotesAreReadInTheirOrder()
    {
        var notes = ReleaseNotesJson.Parse(
            """
            {
              "releases": [
                { "version": "0.1.4", "changes": ["Find in deck (Ctrl+F)", "What's new banner"] },
                { "version": "0.1.3", "changes": ["Cheapest printing by default"] }
              ]
            }
            """);

        Assert.Equal(["0.1.4", "0.1.3"], notes.Select(note => note.Version));
        Assert.Equal(["Find in deck (Ctrl+F)", "What's new banner"], notes[0].Changes);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{ "releases": [ { "changes": ["x"] } ] }""")]
    [InlineData("""{ "releases": [ { "version": "0.1.3" } ] }""")]
    public void MalformedNotesAreRefusedWithAReadableMessage(string json)
    {
        var refused = Assert.Throws<FormatException>(() => ReleaseNotesJson.Parse(json));

        Assert.StartsWith("The release notes are not valid", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheShippedNotesLoadAndAreAFileOfTheRepository()
    {
        var notes = await new EmbeddedReleaseNotesSource().LoadAsync();

        Assert.NotEmpty(notes);
        Assert.All(notes, note => Assert.NotEmpty(note.Changes));
        Assert.True(System.IO.File.Exists(XamlFiles.Path("src/CommanderDeckBuilder.Data/ReleaseNotes/release-notes.json")));
    }

    [Fact]
    public async Task TheLastSeenVersionIsKeptBetweenRuns()
    {
        var root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mtggit-whatsnew-" + Guid.NewGuid().ToString("N"));
        try
        {
            var paths = new LocalStoragePaths(root);
            Assert.Null(await new FileWhatsNewStore(paths).GetLastSeenVersionAsync());

            await new FileWhatsNewStore(paths).SetLastSeenVersionAsync("0.1.4");

            Assert.Equal("0.1.4", await new FileWhatsNewStore(paths).GetLastSeenVersionAsync());
        }
        finally
        {
            TempFolder.Delete(root);
        }
    }
}
