using System.Windows.Controls;
using System.Xml.Linq;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Every dialog is an overlay inside the main window, not a separate OS window (round 4, R8).
public sealed class InWindowDialogTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private const string Accept = "{x:Static local:DialogCommands.Accept}";
    private const string Cancel = "{x:Static local:DialogCommands.Cancel}";

    public static TheoryData<string> DialogViews => new()
    {
        "ChooseFolderView", "ConfirmView", "ExportDeckView", "HistoryView", "ImportDeckView", "NewDeckView", "PrintingSelectorView", "TextPromptView",
        "BranchesView", "MergeView", "LibraryBackupView",
    };

    [Fact]
    public void OpeningADialogPutsItOnTopOfTheStack()
    {
        var host = new DialogHost();

        var first = host.Open("History", "history view");
        var second = host.Open("Reset 'main' (hard)", "confirm view");

        Assert.True(host.IsOpen);
        Assert.Equal([first, second], host.Frames);
        Assert.Same(second, host.Top);
        Assert.Equal(("Reset 'main' (hard)", "confirm view"), (second.Title, second.Content));
    }

    [Fact]
    public void ClosingADialogGivesItsResultAndRevealsTheOneBelow()
    {
        var host = new DialogHost();
        var first = host.Open("History", "history view");
        var closed = 0;
        var second = host.Open("Confirm", "confirm view", () => closed++);

        host.Close(second, result: true);
        host.Close(second, result: false); // already closed: nothing happens

        Assert.True(second.Result);
        Assert.Equal(1, closed);
        Assert.Same(first, host.Top);
        host.Close(first, result: false);
        Assert.False(host.IsOpen);
        Assert.Null(host.Top);
    }

    [Fact]
    public void AButtonFindsTheDialogItBelongsTo()
    {
        Sta.Run(() =>
        {
            var frame = new DialogHost().Open("Title", "content");
            var button = new Button();
            _ = new Border { Tag = frame, Child = new StackPanel { Children = { button } } };

            Assert.Same(frame, DialogCommands.FrameOf(button));
            Assert.Null(DialogCommands.FrameOf(new Button()));
        });
    }

    [Fact]
    public void OnlyTheMainWindowIsAWindow()
    {
        var windows = System.IO.Directory.GetFiles(XamlFiles.Path("src/CommanderDeckBuilder.UI"), "*.xaml")
            .Where(file => XDocument.Load(file).Root!.Name == Presentation + "Window")
            .Select(System.IO.Path.GetFileName);

        Assert.Equal(["MainWindow.xaml"], windows);
    }

    [Theory]
    [MemberData(nameof(DialogViews))]
    public void EveryDialogIsAUserControlThatClosesThroughTheDialogCommands(string view)
    {
        var xaml = XDocument.Load(XamlFiles.Path($"src/CommanderDeckBuilder.UI/{view}.xaml"));

        Assert.Equal(Presentation + "UserControl", xaml.Root!.Name);
        var buttons = xaml.Descendants(Presentation + "Button").ToArray();
        Assert.DoesNotContain(buttons, button => button.Attribute("IsCancel") is not null || button.Attribute("Click") is not null);
        Assert.Contains(buttons, button => (string?)button.Attribute("Command") is Accept or Cancel);
    }

    [Fact]
    public void EveryDialogViewLoadsItsXaml()
    {
        Sta.Run(() =>
        {
            UserControl[] views =
            [
                new ChooseFolderView([]), new ConfirmView("Sure?"), new ExportDeckView(), new HistoryView(), new ImportDeckView(),
                new NewDeckView(), new PrintingSelectorView(), new TextPromptView("text"),
                new BranchesView(), new MergeView(), new LibraryBackupView(),
            ];

            Assert.All(views, view => Assert.NotNull(view.Content));
        });
    }

    [Fact]
    public void TheMainWindowShowsTheDialogsOverADimmedBackdrop()
    {
        var window = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/MainWindow.xaml"));

        var layer = window.Descendants(Presentation + "ItemsControl").Single(items => (string?)items.Attribute("ItemsSource") == "{Binding Frames}");
        Assert.Equal("DialogLayer", (string?)layer.Attributes().Single(attribute => attribute.Name.LocalName == "Name"));
        Assert.Contains(layer.Descendants(), element => (string?)element.Attribute("Fill") == "{DynamicResource OverlayBackdropBrush}");
        Assert.Contains(layer.Descendants(Presentation + "ContentPresenter"), presenter => (string?)presenter.Attribute("Content") == "{Binding Content}");
        Assert.Contains("OverlayBackdropBrush", BaseThemeService.ResourceKeys);
    }
}
