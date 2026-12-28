using System.Globalization;
using System.Text.Json;
using CommanderDeckBuilder.Core;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Data;

/// \brief Stores the deck library in the local SQLite database.
public sealed class SqliteDeckRepository : IDeckRepository
{
    private readonly LocalStoragePaths _paths;

    /// \brief Creates the repository over the configured local database.
    /// \param paths The local storage paths containing the database.
    public SqliteDeckRepository(LocalStoragePaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = paths;
    }

    /// <inheritdoc />
    public async Task SaveAsync(Guid id, string name, Deck deck, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(deck);

        // Snapshot before the first await: the UI thread may keep editing the deck while the rows are written.
        var deckRow = ToDeckRow(id, name, deck, DateTimeOffset.UtcNow);
        var cardRows = deck.Entries
            .Select((entry, position) => new CardRow(
                deckRow.Id,
                position,
                entry.OracleId,
                entry.SelectedPrintingScryfallId,
                entry.Zone.ToString(),
                entry.Quantity,
                JsonSerializer.Serialize(entry.Tags)))
            .ToArray();

        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO Decks (
                Id, Name, PrimaryCommanderName, PrimaryCommanderIdentity,
                SecondaryCommanderName, SecondaryCommanderIdentity, SecondaryCommanderMechanic,
                HasPendingChanges, CreatedAt, UpdatedAt)
            VALUES (
                @Id, @Name, @PrimaryCommanderName, @PrimaryCommanderIdentity,
                @SecondaryCommanderName, @SecondaryCommanderIdentity, @SecondaryCommanderMechanic,
                @HasPendingChanges, @UpdatedAt, @UpdatedAt)
            ON CONFLICT (Id) DO UPDATE SET
                Name = excluded.Name,
                PrimaryCommanderName = excluded.PrimaryCommanderName,
                PrimaryCommanderIdentity = excluded.PrimaryCommanderIdentity,
                SecondaryCommanderName = excluded.SecondaryCommanderName,
                SecondaryCommanderIdentity = excluded.SecondaryCommanderIdentity,
                SecondaryCommanderMechanic = excluded.SecondaryCommanderMechanic,
                HasPendingChanges = excluded.HasPendingChanges,
                UpdatedAt = excluded.UpdatedAt
            """,
            deckRow,
            transaction,
            cancellationToken: cancellationToken));
        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM DeckCards WHERE DeckId = @Id",
            new { deckRow.Id },
            transaction,
            cancellationToken: cancellationToken));
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO DeckCards (DeckId, Position, OracleId, PrintingId, Zone, Quantity, Tags)
            VALUES (@DeckId, @Position, @OracleId, @PrintingId, @Zone, @Quantity, @Tags)
            """,
            cardRows,
            transaction,
            cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task SaveRecordAsync(Guid id, GameRecord record, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE Decks SET Wins = @Wins, Losses = @Losses WHERE Id = @Id",
            new { Id = id.ToString("D"), record.Wins, record.Losses },
            cancellationToken: cancellationToken));
    }

    /// <inheritdoc />
    public async Task SaveNotesAsync(Guid id, string notes, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notes);
        await using var connection = await OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO DeckNotes (DeckId, Notes) VALUES (@Id, @Notes)
            ON CONFLICT (DeckId) DO UPDATE SET Notes = excluded.Notes
            """,
            new { Id = id.ToString("D"), Notes = notes },
            cancellationToken: cancellationToken));
    }

    /// <inheritdoc />
    public async Task<SavedDeck?> LoadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        var deckRow = await connection.QuerySingleOrDefaultAsync<DeckRow>(new CommandDefinition(
            $"{SelectDecks} WHERE Id = @Id",
            new { Id = id.ToString("D") },
            cancellationToken: cancellationToken));
        if (deckRow is null)
        {
            return null;
        }

        var cards = await connection.QueryAsync<LoadedCardRow>(new CommandDefinition(
            """
            SELECT
                DeckCards.OracleId, DeckCards.PrintingId, DeckCards.Zone, DeckCards.Quantity, DeckCards.Tags,
                OracleCards.Name AS CardName, OracleCards.TypeLine, OracleCards.ColorIdentity, OracleCards.Cmc AS ManaValue
            FROM DeckCards
            LEFT JOIN OracleCards ON OracleCards.OracleId = DeckCards.OracleId
            WHERE DeckCards.DeckId = @Id
            ORDER BY DeckCards.Position
            """,
            new { deckRow.Id },
            cancellationToken: cancellationToken));

        var entries = cards.Select(card => new DeckCardEntry(
            card.OracleId,
            card.PrintingId,
            (int)card.Quantity,
            Enum.Parse<DeckZone>(card.Zone),
            JsonSerializer.Deserialize<string[]>(card.Tags),
            card.CardName is null ? null : new OracleCard(card.CardName, card.TypeLine ?? "", ColorIdentity.Parse(card.ColorIdentity ?? ""), (decimal)(card.ManaValue ?? 0))));
        var notes = await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT Notes FROM DeckNotes WHERE DeckId = @Id",
            new { deckRow.Id },
            cancellationToken: cancellationToken));
        var deck = Deck.Restore(
            PrimaryCommanderOf(deckRow),
            SecondaryCommanderOf(deckRow),
            entries,
            isDirty: deckRow.HasPendingChanges != 0);

        return new SavedDeck(id, deckRow.Name, deck, new GameRecord((int)deckRow.Wins, (int)deckRow.Losses), notes ?? string.Empty);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> ListTagsAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        var lists = await connection.QueryAsync<string>(new CommandDefinition(
            "SELECT DISTINCT Tags FROM DeckCards WHERE Tags <> '[]'", cancellationToken: cancellationToken));
        return lists
            .SelectMany(list => JsonSerializer.Deserialize<string[]>(list) ?? [])
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<DeckSummary>> ListAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<DeckRow>(new CommandDefinition(SelectDecks, cancellationToken: cancellationToken));
        return rows.Select(ToSummary).ToArray();
    }

    /// <inheritdoc />
    public async Task SaveFavoritesAsync(FavoriteRanking ranking, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ranking);
        var ranks = ranking.Decks.Select((id, index) => new { Id = id.ToString("D"), Rank = index + 1 }).ToArray();

        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE Decks SET FavoriteRank = NULL", transaction: transaction, cancellationToken: cancellationToken));
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE Decks SET FavoriteRank = @Rank WHERE Id = @Id", ranks, transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<DeckFolder>> ListFoldersAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        var rows = await connection.QueryAsync<FolderRow>(new CommandDefinition(
            "SELECT Id, Name, ParentId FROM Folders", cancellationToken: cancellationToken));
        return rows
            .Select(row => new DeckFolder(Guid.Parse(row.Id), row.Name, row.ParentId is null ? null : Guid.Parse(row.ParentId)))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task SaveFolderAsync(DeckFolder folder, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(folder);
        await using var connection = await OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO Folders (Id, Name, ParentId) VALUES (@Id, @Name, @ParentId)
            ON CONFLICT (Id) DO UPDATE SET Name = excluded.Name, ParentId = excluded.ParentId
            """,
            new { Id = folder.Id.ToString("D"), folder.Name, ParentId = folder.ParentId?.ToString("D") },
            cancellationToken: cancellationToken));
    }

    /// <inheritdoc />
    public async Task DeleteFolderAsync(Guid folderId, CancellationToken cancellationToken = default)
    {
        var id = folderId.ToString("D");
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var parentId = await connection.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT ParentId FROM Folders WHERE Id = @Id", new { Id = id }, transaction, cancellationToken: cancellationToken));
        var arguments = new { Id = id, ParentId = parentId };
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE Folders SET ParentId = @ParentId WHERE ParentId = @Id", arguments, transaction, cancellationToken: cancellationToken));
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE Decks SET FolderId = @ParentId WHERE FolderId = @Id", arguments, transaction, cancellationToken: cancellationToken));
        await connection.ExecuteAsync(new CommandDefinition(
            "DELETE FROM Folders WHERE Id = @Id", arguments, transaction, cancellationToken: cancellationToken));
        await transaction.CommitAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task MoveDeckAsync(Guid deckId, Guid? folderId, CancellationToken cancellationToken = default)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await connection.ExecuteAsync(new CommandDefinition(
            "UPDATE Decks SET FolderId = @FolderId WHERE Id = @Id",
            new { Id = deckId.ToString("D"), FolderId = folderId?.ToString("D") },
            cancellationToken: cancellationToken));
    }

    /// <inheritdoc />
    /// \details One transaction; the history tables (DeckCommits, DeckBranches) live in the same database.
    public async Task DeleteDeckAsync(Guid deckId, CancellationToken cancellationToken = default)
    {
        var arguments = new { Id = deckId.ToString("D") };
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        foreach (var sql in new[]
        {
            "DELETE FROM DeckCards WHERE DeckId = @Id",
            "DELETE FROM DeckNotes WHERE DeckId = @Id",
            "DELETE FROM DeckBranches WHERE DeckId = @Id",
            "DELETE FROM DeckCommits WHERE DeckId = @Id",
            "DELETE FROM Decks WHERE Id = @Id",
        })
        {
            await connection.ExecuteAsync(new CommandDefinition(sql, arguments, transaction, cancellationToken: cancellationToken));
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private const string SelectDecks =
        """
        SELECT
            Id, Name, PrimaryCommanderName, PrimaryCommanderIdentity,
            SecondaryCommanderName, SecondaryCommanderIdentity, SecondaryCommanderMechanic,
            HasPendingChanges, UpdatedAt, FavoriteRank, FolderId, Wins, Losses
        FROM Decks
        """;

    private async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new SqliteConnection(_paths.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    private static DeckSummary ToSummary(DeckRow row)
    {
        var primary = PrimaryCommanderOf(row);
        var secondary = SecondaryCommanderOf(row);
        return new DeckSummary(
            Guid.Parse(row.Id),
            row.Name,
            new[] { primary, secondary }.OfType<DeckCommander>().Select(commander => commander.Name).ToArray(),
            Deck.EffectiveColorIdentityOf(primary, secondary),
            row.FavoriteRank is { } rank ? (int)rank : null,
            row.FolderId is null ? null : Guid.Parse(row.FolderId));
    }

    private static DeckCommander PrimaryCommanderOf(DeckRow row) =>
        new(row.PrimaryCommanderName, ColorIdentity.Parse(row.PrimaryCommanderIdentity));

    private static DeckCommander? SecondaryCommanderOf(DeckRow row) =>
        row.SecondaryCommanderName is null
            ? null
            : new DeckCommander(
                row.SecondaryCommanderName,
                ColorIdentity.Parse(row.SecondaryCommanderIdentity ?? ""),
                Enum.Parse<DeckCommanderMechanic>(row.SecondaryCommanderMechanic!));

    private static DeckRow ToDeckRow(Guid id, string name, Deck deck, DateTimeOffset now) =>
        new(
            id.ToString("D"),
            name,
            deck.PrimaryCommander.Name,
            deck.PrimaryCommander.Identity.ToString(),
            deck.SecondaryCommander?.Name,
            deck.SecondaryCommander?.Identity.ToString(),
            deck.SecondaryCommander?.Mechanic.ToString(),
            deck.IsDirty ? 1 : 0,
            now.ToString("O", CultureInfo.InvariantCulture));

    private sealed record DeckRow(
        string Id,
        string Name,
        string PrimaryCommanderName,
        string PrimaryCommanderIdentity,
        string? SecondaryCommanderName,
        string? SecondaryCommanderIdentity,
        string? SecondaryCommanderMechanic,
        long HasPendingChanges,
        string UpdatedAt,
        long? FavoriteRank = null,
        string? FolderId = null,
        long Wins = 0,
        long Losses = 0);

    private sealed record FolderRow(string Id, string Name, string? ParentId);

    private sealed record CardRow(
        string DeckId,
        int Position,
        string OracleId,
        string PrintingId,
        string Zone,
        int Quantity,
        string Tags);

    private sealed record LoadedCardRow(
        string OracleId,
        string PrintingId,
        string Zone,
        long Quantity,
        string Tags,
        string? CardName,
        string? TypeLine,
        string? ColorIdentity,
        double? ManaValue);
}
