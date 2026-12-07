using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Import a pasted list from the Home; export the open deck from the builder (#7 in the app).
public sealed class ImportExportTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");

    [Fact]
    public async Task ImportingCreatesOpensAndSavesTheDeckUnderTheTypedName()
    {
        var harness = Harness();
        var dialog = harness.CreateImportDeck();
        dialog.Text = "1 Krenko, Mob Boss\n1 Sol Ring";
        dialog.Name = " Goblins ";

        await dialog.ImportCommand.ExecuteAsync(null);

        Assert.Equal("Goblins", harness.Session.DeckName);
        Assert.Equal(["Krenko, Mob Boss", "Sol Ring"], harness.Session.Deck!.Entries.Select(entry => entry.CardName));
        await harness.Session.PendingSave;
        Assert.Contains(harness.Decks.Saved.Values, saved => saved.Name == "Goblins");
        Assert.True(dialog.DeckCreated);
        Assert.True(dialog.IsDone);
    }

    [Fact]
    public async Task WithoutANameTheDeckIsNamedAfterItsCommander()
    {
        var harness = Harness();
        var dialog = harness.CreateImportDeck();
        dialog.Text = "1 Krenko, Mob Boss";

        await dialog.ImportCommand.ExecuteAsync(null);

        Assert.Equal("Krenko, Mob Boss", harness.Session.DeckName);
    }

    [Fact]
    public async Task SkippedLinesAreListedAndTheDialogStaysOpen()
    {
        var harness = Harness();
        var dialog = harness.CreateImportDeck();
        dialog.Text = "1 Krenko, Mob Boss\n1 Bananas\n1 Sol Ring";

        await dialog.ImportCommand.ExecuteAsync(null);

        Assert.True(dialog.DeckCreated);
        Assert.False(dialog.IsDone);
        Assert.Equal("Imported 2 cards. These lines were skipped:", dialog.Summary);
        Assert.Equal(["Line 2: Unknown card: Bananas."], dialog.Problems);
        Assert.False(dialog.ImportCommand.CanExecute(null)); // a second click would save the deck twice
    }

    [Fact]
    public async Task WhenNoDeckCanBeMadeNothingOpens()
    {
        var harness = Harness();
        var dialog = harness.CreateImportDeck();
        dialog.Text = "Deck:\n1 Sol Ring";

        await dialog.ImportCommand.ExecuteAsync(null);

        Assert.Null(harness.Session.Deck);
        Assert.False(dialog.DeckCreated);
        Assert.Equal("No deck was created:", dialog.Summary);
        Assert.Equal(["No Commander: write it on the first line or under \"Commander:\"."], dialog.Problems);
    }

    [Fact]
    public async Task AnEmptyListIsNotImported()
    {
        var harness = Harness();
        var dialog = harness.CreateImportDeck();

        await dialog.ImportCommand.ExecuteAsync(null);

        Assert.Equal("Paste a deck list first.", dialog.Summary);
        Assert.Null(harness.Session.Deck);
    }

    [Fact]
    public async Task TheHomeOpensTheBuilderAfterASuccessfulImport()
    {
        var harness = Harness();
        var shell = harness.CreateShell();
        var dialog = harness.CreateImportDeck();
        dialog.Text = "1 Krenko, Mob Boss";
        await dialog.ImportCommand.ExecuteAsync(null); // what the user does inside the modal
        harness.ImportDeckDialog = dialog;

        shell.Home.ImportDeckCommand.Execute(null);

        Assert.Same(shell.Builder, shell.CurrentPage);
    }

    [Fact]
    public void ACancelledImportStaysOnTheHome()
    {
        var harness = Harness();
        var shell = harness.CreateShell();

        shell.Home.ImportDeckCommand.Execute(null);

        Assert.Same(shell.Home, shell.CurrentPage);
    }

    [Fact]
    public async Task TheExportShowsTheMoxfieldTextThenThePlainTextOfTheOpenDeck()
    {
        var harness = Harness();
        var main = harness.CreateMainViewModel();
        await ImportAsync(harness, "1 Krenko, Mob Boss\n1 Sol Ring #ramp");
        ExportDeckViewModel? shown = null;
        harness.Dialogs.OnExportDeck = dialog => shown = dialog;

        await main.ExportCommand.ExecuteAsync(null);

        Assert.NotNull(shown);
        Assert.Equal(await new DeckExportService(harness.Printings).ToMoxfieldAsync(harness.Session.Deck!), shown.Text);
        shown.IsPlainText = true;
        await shown.CurrentRefresh;
        Assert.Equal(new DeckExportService(harness.Printings).ToPlainText(harness.Session.Deck!), shown.Text);
    }

    [Fact]
    public async Task CopyPutsTheTextOnTheClipboard()
    {
        var harness = Harness();
        await ImportAsync(harness, "1 Krenko, Mob Boss");
        var dialog = harness.CreateExportDeck();
        await dialog.RefreshAsync();

        dialog.CopyCommand.Execute(null);

        Assert.Equal(dialog.Text, harness.Clipboard.Text);
        Assert.Equal("Copied to the clipboard.", dialog.Status);
    }

    [Fact]
    public async Task ABusyClipboardIsReportedInsteadOfCrashing()
    {
        var harness = Harness();
        await ImportAsync(harness, "1 Krenko, Mob Boss");
        var dialog = harness.CreateExportDeck();
        await dialog.RefreshAsync();
        harness.Clipboard.Fails = true; // another program holds the clipboard (CLIPBRD_E_CANT_OPEN)

        dialog.CopyCommand.Execute(null);

        Assert.Equal("The clipboard is busy (another program is using it). Try Copy again.", dialog.Status);
    }

    [Fact]
    public void TheHomeAndTheBuilderOfferImportAndExport()
    {
        var home = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/HomeView.xaml"));
        var builder = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));

        Assert.Contains(home.Descendants(Presentation + "Button"), button => (string?)button.Attribute("Command") == "{Binding ImportDeckCommand}");
        Assert.Contains(builder.Descendants(Presentation + "Button"), button => (string?)button.Attribute("Command") == "{Binding ExportCommand}");
    }

    [Fact]
    public void TheDialogsBindTheirText()
    {
        var import = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/ImportDeckView.xaml"));
        var export = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/ExportDeckView.xaml"));

        Assert.Contains(import.Descendants(Presentation + "TextBox"),
            box => (string?)box.Attribute("Text") == "{Binding Text, UpdateSourceTrigger=PropertyChanged}" && (string?)box.Attribute("AcceptsReturn") == "True");
        Assert.Contains(import.Descendants(Presentation + "Button"), button => (string?)button.Attribute("Command") == "{Binding ImportCommand}");
        Assert.Contains(export.Descendants(Presentation + "TextBox"), box => (string?)box.Attribute("Text") == "{Binding Text, Mode=OneWay}");
        Assert.Contains(export.Descendants(Presentation + "Button"), button => (string?)button.Attribute("Command") == "{Binding CopyCommand}");
    }

    private static UiHarness Harness()
    {
        var harness = new UiHarness();
        foreach (var (card, set, number) in new[] { (Cards.Krenko, "M13", "141"), (SolRing, "CMM", "214") })
        {
            harness.Catalog.AddPrinting(card, set, number, new DateOnly(2020, 1, 1));
            harness.Printings.Add(card, set, number, new DateOnly(2020, 1, 1));
        }

        return harness;
    }

    private static async Task ImportAsync(UiHarness harness, string text)
    {
        var dialog = harness.CreateImportDeck();
        dialog.Text = text;
        await dialog.ImportCommand.ExecuteAsync(null);
    }
}
