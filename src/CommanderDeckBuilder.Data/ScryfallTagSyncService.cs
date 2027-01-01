using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using CommanderDeckBuilder.Core;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Data;

/// \brief Keeps Scryfall's community tags (Tagger, bulk dataset "oracle-tags") in the local database.
/// \details The tags change little from day to day: they are downloaded again when Scryfall's are a week newer.
public sealed class ScryfallTagSyncService : IBackgroundDownload
{
    private const string DatasetName = "oracle-tags";
    private static readonly TimeSpan MaximumAge = TimeSpan.FromDays(7);

    private readonly LocalStoragePaths _paths;
    private readonly ScryfallBulkMetadataClient _metadata;
    private readonly HttpClient _http;

    /// \brief Creates the service.
    /// \param paths The local storage paths.
    /// \param metadata Tells where the dataset is.
    /// \param http Downloads the dataset.
    public ScryfallTagSyncService(LocalStoragePaths paths, ScryfallBulkMetadataClient metadata, HttpClient http)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(http);
        _paths = paths;
        _metadata = metadata;
        _http = http;
    }

    /// <inheritdoc />
    public string Name => "Scryfall tags";

    /// <inheritdoc />
    public async Task DownloadAsync(CancellationToken cancellationToken = default)
    {
        var remote = await _metadata.GetMetadataAsync(DatasetName, cancellationToken);
        await using var connection = new SqliteConnection(_paths.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        var stored = await connection.ExecuteScalarAsync<string?>("SELECT UpdatedAt FROM SyncMetadata WHERE DatasetName = @DatasetName", new { DatasetName });
        if (stored is not null && remote.UpdatedAt - DateTimeOffset.Parse(stored, CultureInfo.InvariantCulture) < MaximumAge)
        {
            return;
        }

        var tags = await ReadAsync(remote.DownloadUri, cancellationToken);
        if (tags.Count == 0)
        {
            throw new InvalidDataException("Scryfall's tag dataset is empty.");
        }

        await using var transaction = connection.BeginTransaction();
        SqliteOracleTags.Replace(connection, transaction, tags);
        await connection.ExecuteAsync(
            "INSERT OR REPLACE INTO SyncMetadata (DatasetName, UpdatedAt) VALUES (@DatasetName, @UpdatedAt)",
            new { DatasetName, UpdatedAt = remote.UpdatedAt.ToString("O", CultureInfo.InvariantCulture) },
            transaction);
        await transaction.CommitAsync(cancellationToken);
    }

    /// \brief Downloads the gzipped JSON Lines file, one tag per line.
    private async Task<IReadOnlyList<(OracleTag Tag, IReadOnlyList<string> OracleIds)>> ReadAsync(Uri uri, CancellationToken cancellationToken)
    {
        using var response = await _http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var gzip = new GZipStream(await response.Content.ReadAsStreamAsync(cancellationToken), CompressionMode.Decompress);
        using var reader = new StreamReader(gzip);
        var tags = new List<(OracleTag, IReadOnlyList<string>)>();
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            if (JsonSerializer.Deserialize<TagDocument>(line) is not { Id: { } id, Slug: { } slug } tag)
            {
                throw new InvalidDataException("Scryfall's tag dataset has a tag without a name.");
            }

            tags.Add((new OracleTag(id, slug, tag.ParentIds ?? []), (tag.Taggings ?? []).Select(tagging => tagging.OracleId).OfType<string>().ToArray()));
        }

        return tags;
    }

    private sealed record TagDocument(
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("slug")] string? Slug,
        [property: JsonPropertyName("parent_ids")] string[]? ParentIds,
        [property: JsonPropertyName("taggings")] TaggingDocument[]? Taggings);

    private sealed record TaggingDocument([property: JsonPropertyName("oracle_id")] string? OracleId);
}
