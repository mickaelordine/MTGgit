using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief Plain-text and Moxfield deck lists become parsed lines (#7).
public sealed class DeckListParserTests
{
    [Fact]
    public void APlainLineGivesQuantityAndName()
    {
        var line = Assert.Single(DeckListParser.Parse("1 Sol Ring").Lines);

        Assert.Equal((1, 1, "Sol Ring", null, null), (line.LineNumber, line.Quantity, line.Name, line.SetCode, line.CollectorNumber));
        Assert.Empty(line.Tags);
        Assert.Equal(DeckListSection.Unspecified, line.Section);
    }

    [Fact]
    public void AnXAfterTheQuantityIsAccepted()
    {
        Assert.Equal(2, Assert.Single(DeckListParser.Parse("2x Island").Lines).Quantity);
    }

    [Fact]
    public void AMoxfieldLineGivesSetCollectorNumberAndTagsAndIgnoresTheFoilMarker()
    {
        var line = Assert.Single(DeckListParser.Parse("1 Sol Ring (CMM) 214 *F* #ramp #!staple").Lines);

        Assert.Equal(("Sol Ring", "CMM", "214"), (line.Name, line.SetCode, line.CollectorNumber));
        Assert.Equal(["#ramp", "#!staple"], line.Tags);
    }

    [Fact]
    public void SplitCardNamesAndOddCollectorNumbersAreKept()
    {
        var line = Assert.Single(DeckListParser.Parse("1 Fire // Ice (MH2) 290★").Lines);

        Assert.Equal(("Fire // Ice", "MH2", "290★"), (line.Name, line.SetCode, line.CollectorNumber));
    }

    [Fact]
    public void HeadersSetTheSectionOfTheFollowingLines()
    {
        var parsed = DeckListParser.Parse("""
            Commander:
            1 Krenko, Mob Boss
            Deck
            1 Sol Ring
            SIDEBOARD:
            1 Lightning Bolt
            Maybeboard:
            1 Goblin Guide
            considering
            1 Shock
            """);

        Assert.Equal(
            [DeckListSection.Commander, DeckListSection.Mainboard, DeckListSection.Sideboard, DeckListSection.Considering, DeckListSection.Considering],
            parsed.Lines.Select(line => line.Section));
        Assert.Empty(parsed.Problems);
    }

    [Theory]
    [InlineData("Mainboard:")]
    [InlineData("main")]
    [InlineData("Commanders")]
    public void HeaderAliasesAreRecognized(string header)
    {
        var parsed = DeckListParser.Parse(header + "\n1 Sol Ring");

        Assert.NotEqual(DeckListSection.Unspecified, Assert.Single(parsed.Lines).Section);
        Assert.Empty(parsed.Problems);
    }

    [Fact]
    public void BlankLinesOnlySeparateAndLineNumbersCountThem()
    {
        var parsed = DeckListParser.Parse("1 Sol Ring\r\n\r\n   \r\n1 Arcane Signet\n");

        Assert.Equal([1, 4], parsed.Lines.Select(line => line.LineNumber));
        Assert.Empty(parsed.Problems);
    }

    [Theory]
    [InlineData("hello there", "Not a deck list line (expected \"1 Card Name\").")]
    [InlineData("0 Sol Ring", "The quantity must be at least 1.")]
    public void MalformedLinesAreReportedWithTheirNumber(string text, string message)
    {
        var parsed = DeckListParser.Parse("1 Sol Ring\n" + text);

        Assert.Single(parsed.Lines);
        var problem = Assert.Single(parsed.Problems);
        Assert.Equal((2, text, message), (problem.LineNumber, problem.Text, problem.Message));
    }

    [Fact]
    public void EmptyTextGivesNothing()
    {
        var parsed = DeckListParser.Parse("  \n ");

        Assert.Empty(parsed.Lines);
        Assert.Empty(parsed.Problems);
    }
}
