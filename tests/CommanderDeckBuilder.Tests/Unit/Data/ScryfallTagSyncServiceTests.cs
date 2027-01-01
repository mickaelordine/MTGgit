using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text;
using CommanderDeckBuilder.Data;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Tests;

/// \brief Scryfall's community tags are kept in the local database (ScryLens, slice 2).
public sealed class ScryfallTagSyncServiceTests
{
    private const string Tags = """
        {"object":"tag","id":"t-child","slug":"removal-creature","type":"oracle","parent_ids":["t-root"],"taggings":[{"oracle_id":"o-murder","weight":"median"},{"oracle_id":"o-bolt"}]}
        {"object":"tag","id":"t-root","slug":"removal","type":"oracle","parent_ids":[],"taggings":[]}
        """;

    [Fact]
    public async Task TheTagsAndTheTaggedCardsAreStored()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var scryfall = new TagServer();

        await Sync(fixture, scryfall);

        Assert.Equal(["removal-creature:o-bolt", "removal-creature:o-murder"], Taggings(fixture));
        var index = await SqliteOracleTags.ReadAsync(Open(fixture), CancellationToken.None);
        Assert.Equal(["removal", "removal-creature"], index.TagsAndAncestorsOf("o-murder").Order());
    }

    [Fact]
    public async Task TagsLessThanAWeekOldAreNotDownloadedAgainAndOlderOnesAreReplaced()
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var scryfall = new TagServer();
        await Sync(fixture, scryfall);

        scryfall.UpdatedAt = "2026-12-07T00:00:00Z";
        await Sync(fixture, scryfall);
        Assert.Equal(1, scryfall.Downloads);

        scryfall.UpdatedAt = "2026-12-08T00:00:00Z";
        scryfall.Body = """{"id":"t-new","slug":"ramp","parent_ids":[],"taggings":[{"oracle_id":"o-sol"}]}""";
        await Sync(fixture, scryfall);
        Assert.Equal(["ramp:o-sol"], Taggings(fixture));
    }

    [Theory]
    [InlineData("{ broken")]
    [InlineData("")] // an empty file is not a reason to forget every tag
    public async Task ABrokenDownloadKeepsTheTagsAlreadyThere(string body)
    {
        using var fixture = new SearchStorageFixture();
        fixture.Initialize();
        var scryfall = new TagServer();
        await Sync(fixture, scryfall);
        scryfall.UpdatedAt = "2027-01-01T00:00:00Z";
        scryfall.Body = body;

        await Assert.ThrowsAnyAsync<Exception>(() => Sync(fixture, scryfall));

        Assert.Equal(2, Taggings(fixture).Length);
    }

    private static async Task Sync(SearchStorageFixture fixture, TagServer server)
    {
        using var client = new HttpClient(server, disposeHandler: false);
        await new ScryfallTagSyncService(fixture.Paths, new ScryfallBulkMetadataClient(client), client).DownloadAsync();
    }

    private static string[] Taggings(SearchStorageFixture fixture)
    {
        using var connection = Open(fixture);
        return connection.Query<string>(
            "SELECT Slug || ':' || OracleId FROM CardOracleTags JOIN OracleTags USING (TagNumber) ORDER BY 1").ToArray();
    }

    private static SqliteConnection Open(SearchStorageFixture fixture)
    {
        var connection = new SqliteConnection(fixture.Paths.ConnectionString);
        connection.Open();
        return connection;
    }

    private sealed class TagServer : HttpMessageHandler
    {
        public string UpdatedAt { get; set; } = "2026-12-01T00:00:00Z";

        public string Body { get; set; } = Tags;

        public int Downloads { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.AbsolutePath == "/bulk-data/oracle-tags")
            {
                var json = $$"""{"jsonl_download_uri":"https://data.example.test/tags.jsonl.gz","updated_at":"{{UpdatedAt}}"}""";
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
            }

            Downloads++;
            using var zipped = new System.IO.MemoryStream();
            using (var gzip = new GZipStream(zipped, CompressionMode.Compress))
            {
                gzip.Write(Encoding.UTF8.GetBytes(Body));
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zipped.ToArray()) });
        }
    }
}
