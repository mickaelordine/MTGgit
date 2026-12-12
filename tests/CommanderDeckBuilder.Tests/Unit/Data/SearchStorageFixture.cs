using System.IO;
using Dapper;
using Microsoft.Data.Sqlite;
using CommanderDeckBuilder.Data;

namespace CommanderDeckBuilder.Tests;

internal sealed class SearchStorageFixture : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "CommanderDeckBuilderTests",
        Guid.NewGuid().ToString("N"));

    public SearchStorageFixture()
    {
        Paths = new LocalStoragePaths(_root);
    }

    public LocalStoragePaths Paths { get; }

    public void Initialize()
    {
        new SqliteDatabaseInitializer(Paths).Initialize();
    }

    public void InsertCard(
        string oracleId,
        string name,
        string normalizedName,
        string colorIdentity,
        bool isPossibleCommander,
        string typeLine = "Test",
        string? oracleText = null,
        string? commanderLegality = null,
        decimal manaValue = 0)
    {
        using var connection = new SqliteConnection(Paths.ConnectionString);
        connection.Open();
        connection.Execute(
            """
            INSERT INTO OracleCards (
                OracleId, Name, NormalizedName, Cmc, TypeLine,
                OracleText, ColorIdentity, CommanderLegality)
            VALUES (
                @OracleId, @Name, @NormalizedName, @ManaValue, @TypeLine,
                @OracleText, @ColorIdentity, @CommanderLegality)
            """,
            new
            {
                OracleId = oracleId,
                Name = name,
                NormalizedName = normalizedName,
                ColorIdentity = colorIdentity,
                TypeLine = typeLine,
                OracleText = oracleText,
                CommanderLegality = commanderLegality,
                ManaValue = manaValue,
            });
        if (isPossibleCommander)
        {
            connection.Execute(
                "INSERT INTO Commanders (OracleId) VALUES (@OracleId)",
                new { OracleId = oracleId });
        }
    }

    public void InsertPrinting(string oracleId, string scryfallId, string setCode, string collectorNumber, string? releasedAt, string? priceEur = null, string? priceUsd = null)
    {
        using var connection = new SqliteConnection(Paths.ConnectionString);
        connection.Open();
        connection.Execute(
            """
            INSERT INTO CardPrintings (ScryfallId, OracleId, SetCode, SetName, CollectorNumber, Rarity, ReleasedAt, ImageUriNormal, PriceEur, PriceUsd)
            VALUES (@ScryfallId, @OracleId, @SetCode, @SetName, @CollectorNumber, 'rare', @ReleasedAt, @Image, @PriceEur, @PriceUsd)
            """,
            new
            {
                ScryfallId = scryfallId,
                OracleId = oracleId,
                SetCode = setCode,
                SetName = setCode + " set",
                CollectorNumber = collectorNumber,
                ReleasedAt = releasedAt,
                Image = $"https://cards.test/{setCode}/{collectorNumber}.jpg",
                PriceEur = priceEur,
                PriceUsd = priceUsd,
            });
    }

    public void Dispose() => TempFolder.Delete(_root);
}
