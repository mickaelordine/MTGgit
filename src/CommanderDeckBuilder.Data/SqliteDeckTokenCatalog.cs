using CommanderDeckBuilder.Core;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Data;

/// \brief Finds the tokens cards can make in the local catalog: the Scryfall links of each card (`CardTokens`) and the
/// token objects themselves (`Tokens`: power/toughness and picture, when the snapshot has them).
public sealed class SqliteDeckTokenCatalog : IDeckTokenCatalog
{
    private const string TokensSql = """
        SELECT COALESCE(Tokens.Name, CardTokens.TokenName) AS Name,
               COALESCE(Tokens.TypeLine, CardTokens.TokenTypeLine) AS TypeLine,
               Tokens.PowerToughness,
               CardTokens.TokenScryfallId AS ScryfallId,
               Tokens.ImageUriNormal AS ImageUri
        FROM CardTokens
        LEFT JOIN Tokens ON Tokens.ScryfallId = CardTokens.TokenScryfallId
        WHERE CardTokens.OracleId IN @OracleIds
        ORDER BY 1 COLLATE NOCASE, CardTokens.TokenScryfallId
        """;

    private readonly LocalStoragePaths _paths;

    /// \brief Creates the catalog.
    /// \param paths The local storage paths.
    public SqliteDeckTokenCatalog(LocalStoragePaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = paths;
    }

    /// <inheritdoc />
    /// \details Two tokens are the same when name, type line and power/toughness match (case aside).
    public async Task<IReadOnlyList<DeckToken>> FindTokensAsync(IReadOnlyCollection<string> oracleIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(oracleIds);
        await using var connection = new SqliteConnection(_paths.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<TokenRow>(new CommandDefinition(TokensSql, new { OracleIds = oracleIds }, cancellationToken: cancellationToken));
        // Different printings of the cards link different printings of the same token: one entry per token, the first
        // printing that has a picture.
        return rows
            .Select(row => new DeckToken(row.Name, row.TypeLine, row.PowerToughness, row.ScryfallId, row.ImageUri))
            .GroupBy(token => (token.Name.ToUpperInvariant(), token.TypeLine.ToUpperInvariant(), token.PowerToughness))
            .Select(same => same.FirstOrDefault(token => token.ImageUri is not null) ?? same.First())
            .ToArray();
    }

    /// \brief One row of the query, mapped by column name (with no row SQLite cannot type the COALESCE column, so a
    /// positional record constructor could not be matched).
    private sealed class TokenRow
    {
        public string Name { get; init; } = string.Empty;

        public string TypeLine { get; init; } = string.Empty;

        public string? PowerToughness { get; init; }

        public string ScryfallId { get; init; } = string.Empty;

        public string? ImageUri { get; init; }
    }
}
