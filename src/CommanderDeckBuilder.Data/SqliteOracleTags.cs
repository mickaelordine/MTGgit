using CommanderDeckBuilder.Core;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CommanderDeckBuilder.Data;

/// \brief Scryfall's community tags in the local database (tables OracleTags and CardOracleTags).
internal static class SqliteOracleTags
{
    /// \brief Reads every tag and the cards that have it.
    /// \param connection An open connection.
    /// \param cancellationToken Cancels the read.
    public static async Task<OracleTagIndex> ReadAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        var tags = await connection.QueryAsync<(string Id, string Slug, string ParentIds)>(
            new CommandDefinition("SELECT TagId, Slug, ParentIds FROM OracleTags", cancellationToken: cancellationToken));
        var taggings = await connection.QueryAsync<(string OracleId, string TagId)>(
            new CommandDefinition("SELECT OracleId, TagId FROM CardOracleTags JOIN OracleTags USING (TagNumber)", cancellationToken: cancellationToken));
        return new OracleTagIndex(
            tags.Select(tag => new OracleTag(tag.Id, tag.Slug, tag.ParentIds.Split(' ', StringSplitOptions.RemoveEmptyEntries))),
            taggings);
    }

    /// \brief Replaces every stored tag; the caller owns the transaction.
    /// \param connection An open connection.
    /// \param transaction The transaction of the write.
    /// \param tags The tags with the cards that have them.
    public static void Replace(SqliteConnection connection, SqliteTransaction transaction, IReadOnlyList<(OracleTag Tag, IReadOnlyList<string> OracleIds)> tags)
    {
        connection.Execute("DELETE FROM CardOracleTags; DELETE FROM OracleTags;", transaction: transaction);
        using var insertTag = connection.CreateCommand();
        insertTag.Transaction = transaction;
        insertTag.CommandText = "INSERT INTO OracleTags (TagNumber, TagId, Slug, ParentIds) VALUES ($number, $id, $slug, $parents)";
        var (number, id, slug, parents) = (Parameter(insertTag, "$number"), Parameter(insertTag, "$id"), Parameter(insertTag, "$slug"), Parameter(insertTag, "$parents"));
        // One prepared command for all the rows: there are about 250,000.
        using var insertCard = connection.CreateCommand();
        insertCard.Transaction = transaction;
        insertCard.CommandText = "INSERT OR IGNORE INTO CardOracleTags (OracleId, TagNumber) VALUES ($card, $tag)";
        var (card, cardTag) = (Parameter(insertCard, "$card"), Parameter(insertCard, "$tag"));
        for (var position = 0; position < tags.Count; position++)
        {
            var (tag, oracleIds) = tags[position];
            (number.Value, id.Value, slug.Value, parents.Value) = (position + 1, tag.Id, tag.Slug, string.Join(' ', tag.ParentIds));
            insertTag.ExecuteNonQuery();
            cardTag.Value = position + 1;
            foreach (var oracleId in oracleIds)
            {
                card.Value = oracleId;
                insertCard.ExecuteNonQuery();
            }
        }
    }

    private static SqliteParameter Parameter(SqliteCommand command, string name)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        command.Parameters.Add(parameter);
        return parameter;
    }
}
