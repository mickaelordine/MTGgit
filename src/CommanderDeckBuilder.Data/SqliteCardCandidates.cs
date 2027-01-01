using CommanderDeckBuilder.Core;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Data;

/// \brief Reads catalog cards with what is needed to compare them and to tell whether a deck can play them.
internal static class SqliteCardCandidates
{
    private const string CardsSql = """
        SELECT OracleCards.OracleId, Name, NormalizedName, ColorIdentity, TypeLine, OracleText, CommanderLegality,
               Cmc AS ManaValue, Commanders.OracleId AS CommanderOracleId
        FROM OracleCards
        LEFT JOIN Commanders ON Commanders.OracleId = OracleCards.OracleId
        """;

    /// \brief Reads the cards in a fixed order.
    /// \param connection An open connection.
    /// \param condition A WHERE clause, or an empty text for every card.
    /// \param parameters The parameters of the condition.
    /// \param cancellationToken Cancels the read.
    public static async Task<IReadOnlyList<CardSearchCandidate>> ReadAsync(
        SqliteConnection connection, string condition, object? parameters, CancellationToken cancellationToken)
    {
        var rows = await connection.QueryAsync<CardRow>(
            new CommandDefinition($"{CardsSql}\n{condition}\nORDER BY OracleCards.OracleId", parameters, cancellationToken: cancellationToken));
        return rows.Select(row => new CardSearchCandidate(
            row.OracleId,
            row.Name,
            row.ColorIdentity,
            row.CommanderOracleId is not null,
            row.NormalizedName,
            row.TypeLine,
            row.OracleText,
            row.CommanderLegality,
            (decimal)row.ManaValue)).ToArray();
    }

    private sealed record CardRow(
        string OracleId,
        string Name,
        string NormalizedName,
        string ColorIdentity,
        string TypeLine,
        string? OracleText,
        string? CommanderLegality,
        double ManaValue,
        string? CommanderOracleId);
}
