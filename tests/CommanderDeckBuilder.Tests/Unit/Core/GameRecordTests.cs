using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Wins and losses of a deck at your table (round 6, R4).
public sealed class GameRecordTests
{
    [Fact]
    public void ANewDeckHasPlayedNoGames()
    {
        var record = GameRecord.None;

        Assert.Equal((0, 0, 0, (double?)null), (record.Wins, record.Losses, record.Games, record.WinRate));
    }

    [Fact]
    public void WinsAndLossesGiveTheWinRate()
    {
        var record = GameRecord.None.WithWin().WithWin().WithLoss().WithWin();

        Assert.Equal((3, 1, 4, (double?)0.75), (record.Wins, record.Losses, record.Games, record.WinRate));
    }

    [Fact]
    public void UndoingAGameNeverGoesBelowZero()
    {
        var record = GameRecord.None.WithWin().WithLoss();

        Assert.Equal(new GameRecord(0, 1), record.WithoutWin());
        Assert.Equal(new GameRecord(0, 0), record.WithoutWin().WithoutWin().WithoutLoss().WithoutLoss());
    }

    [Fact]
    public void ARecordCannotBeNegative()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameRecord(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameRecord(0, -1));
    }
}
