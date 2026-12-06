using System.Xml.Linq;

namespace CommanderDeckBuilder.Tests;

/// \brief The card search lives in the builder header, where the Commander search was; a result is added by clicking its name.
public sealed class HeaderSearchTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

    [Fact]
    public void TheCardSearchBoxSitsInTheHeader()
    {
        var header = Header();

        Assert.Contains(header.Descendants(Presentation + "TextBox"),
            box => (string?)box.Attribute("Text") == "{Binding CardSearch.Query, UpdateSourceTrigger=PropertyChanged}");
    }

    [Fact]
    public void TheFullWidthSearchBarIsGone()
    {
        var view = View();

        var rows = view.Root!.Element(Presentation + "Grid")!.Element(Presentation + "Grid.RowDefinitions")!.Elements();
        Assert.Equal(2, rows.Count());
        Assert.Single(view.Descendants(Presentation + "TextBox"),
            box => ((string?)box.Attribute("Text"))?.Contains("CardSearch.Query") == true);
    }

    [Fact]
    public void ClickingAResultNameAddsTheCard()
    {
        var results = Header().Descendants(Presentation + "ItemsControl")
            .Single(items => (string?)items.Attribute("ItemsSource") == "{Binding CardSearch.Results}");

        var button = Assert.Single(results.Descendants(Presentation + "Button"));
        Assert.Equal("{Binding DataContext.CardSearch.AddCommand, RelativeSource={RelativeSource AncestorType=local:DeckBuilderView}}",
            (string?)button.Attribute("Command"));
        Assert.Contains(button.Descendants(Presentation + "TextBlock"), text => (string?)text.Attribute("Text") == "{Binding Name}");
        Assert.DoesNotContain(results.Descendants(), element => (string?)element.Attribute("Content") == "Add");
    }

    private static XDocument View() => XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));

    private static XElement Header() => View().Descendants(Presentation + "Border")
        .First(border => (string?)border.Attribute("Grid.Row") == "0");
}
