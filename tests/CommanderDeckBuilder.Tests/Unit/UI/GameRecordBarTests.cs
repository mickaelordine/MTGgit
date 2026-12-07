using System.Xml.Linq;
using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief The bar under the deck records wins and losses and shows the win rate (round 6, R4).
public sealed class GameRecordBarTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public async Task ADeckWithoutGamesSaysSo()
    {
        var (_, main) = await DeckZonesViewModelTests.OpenDeckAsync();

        Assert.Equal("No games yet", main.GameRecordText);
    }

    [Fact]
    public async Task RecordingGamesShowsTheWinRateAndSavesItWithoutTouchingTheDeck()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        var changes = new List<string?>();
        main.PropertyChanged += (_, e) => changes.Add(e.PropertyName);

        await main.AddWinCommand.ExecuteAsync(null);
        await main.AddWinCommand.ExecuteAsync(null);
        await main.AddWinCommand.ExecuteAsync(null);
        await main.AddLossCommand.ExecuteAsync(null);

        Assert.Equal("3W – 1L · 75%", main.GameRecordText);
        Assert.Contains(nameof(main.GameRecordText), changes);
        Assert.Equal(new GameRecord(3, 1), harness.Decks.Records[harness.Session.DeckId!.Value]);
        Assert.False(main.HasPendingChanges);
        Assert.False(harness.Session.Deck!.IsDirty);
    }

    [Fact]
    public async Task AWrongClickCanBeUndone()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        await main.AddWinCommand.ExecuteAsync(null);
        await main.AddLossCommand.ExecuteAsync(null);

        await main.RemoveWinCommand.ExecuteAsync(null);
        await main.RemoveLossCommand.ExecuteAsync(null);
        await main.RemoveLossCommand.ExecuteAsync(null);

        Assert.Equal("No games yet", main.GameRecordText);
        Assert.Equal(GameRecord.None, harness.Decks.Records[harness.Session.DeckId!.Value]);
    }

    [Fact]
    public async Task OpeningADeckShowsItsRecord()
    {
        var harness = new UiHarness();
        var main = harness.CreateMainViewModel();

        await harness.Session.OpenAsync(new SavedDeck(Guid.NewGuid(), "Goblins", Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R"))), new GameRecord(1, 2)));

        Assert.Equal("1W – 2L · 33%", main.GameRecordText);
    }

    [Fact]
    public async Task ARecordThatCannotBeSavedIsReported()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        harness.Decks.Fails = true;

        await main.AddWinCommand.ExecuteAsync(null);

        Assert.Equal("Saving the deck failed: disk full", main.SaveError);
    }

    [Fact]
    public void TheBarUnderTheDeckBindsTheRecordAndItsButtons()
    {
        var bar = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"))
            .Descendants().Single(element => (string?)element.Attribute(XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml") + "Name") == "GameRecordBar");

        Assert.Contains(bar.Descendants(Presentation + "TextBlock"), text => (string?)text.Attribute("Text") == "{Binding GameRecordText}");
        Assert.Equal(
            ["{Binding AddWinCommand}", "{Binding RemoveWinCommand}", "{Binding AddLossCommand}", "{Binding RemoveLossCommand}"],
            bar.Descendants(Presentation + "Button").Select(button => (string?)button.Attribute("Command")));
    }
}
