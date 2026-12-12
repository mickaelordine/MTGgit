using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Both faces of a double-faced card can be seen: a refresh-shaped button flips the preview (round 9, R1).
public sealed class DoubleFacedPreviewTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly CardSearchResult Delver = Cards.Card("Delver of Secrets // Insectile Aberration", "U", "Creature — Human Wizard // Creature — Human Insect");
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");

    [Fact]
    public async Task ADoubleFacedCardShowsItsFrontAndCanFlipToItsBackAndBack()
    {
        var harness = new UiHarness();
        var printing = harness.Printings.Add(Delver, "ISD", "51", new DateOnly(2011, 9, 30), doubleFaced: true);
        var preview = new CardPreviewViewModel(harness.ImageCache, harness.Printings);

        await preview.ShowSearchResultCommand.ExecuteAsync(Delver);
        Assert.True(preview.HasBackFace);
        Assert.False(preview.IsShowingBack);
        Assert.Equal(FakeImageCacheService.PathFor(printing.ScryfallId), preview.SelectedPrintingImagePath);

        await preview.FlipCommand.ExecuteAsync(null);
        Assert.True(preview.IsShowingBack);
        Assert.Equal(FakeImageCacheService.BackPathFor(printing.ScryfallId), preview.SelectedPrintingImagePath);

        await preview.FlipCommand.ExecuteAsync(null);
        Assert.False(preview.IsShowingBack);
        Assert.Equal(FakeImageCacheService.PathFor(printing.ScryfallId), preview.SelectedPrintingImagePath);
    }

    [Fact]
    public async Task ASingleFacedCardHasNothingToFlip()
    {
        var harness = new UiHarness();
        harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));
        var preview = new CardPreviewViewModel(harness.ImageCache, harness.Printings);

        await preview.ShowSearchResultCommand.ExecuteAsync(SolRing);

        Assert.False(preview.HasBackFace);
        Assert.False(preview.FlipCommand.CanExecute(null));
    }

    [Fact]
    public async Task HoveringAnotherCardShowsItsFrontAgain()
    {
        var harness = new UiHarness();
        harness.Printings.Add(Delver, "ISD", "51", new DateOnly(2011, 9, 30), doubleFaced: true);
        var ring = harness.Printings.Add(SolRing, "CMM", "214", new DateOnly(2023, 8, 4));
        var preview = new CardPreviewViewModel(harness.ImageCache, harness.Printings);
        await preview.ShowSearchResultCommand.ExecuteAsync(Delver);
        await preview.FlipCommand.ExecuteAsync(null);

        await preview.ShowSearchResultCommand.ExecuteAsync(SolRing);

        Assert.False(preview.IsShowingBack);
        Assert.False(preview.HasBackFace);
        Assert.Equal(FakeImageCacheService.PathFor(ring.ScryfallId), preview.SelectedPrintingImagePath);
    }

    [Fact]
    public async Task AnOfflineBackFaceLeavesThePreviewEmptyWithoutCrashing()
    {
        var harness = new UiHarness();
        harness.Printings.Add(Delver, "ISD", "51", new DateOnly(2011, 9, 30), doubleFaced: true);
        var preview = new CardPreviewViewModel(harness.ImageCache, harness.Printings);
        await preview.ShowSearchResultCommand.ExecuteAsync(Delver);
        harness.ImageCache.Fails = true;

        await preview.FlipCommand.ExecuteAsync(null);

        Assert.Null(preview.SelectedPrintingImagePath);
    }

    [Fact]
    public void ThePreviewHasARefreshShapedFlipButtonOnlyForDoubleFacedCards()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));

        var flip = Assert.Single(view.Descendants(Presentation + "Button"), button => (string?)button.Attribute("Command") == "{Binding Preview.FlipCommand}");
        Assert.Equal("{StaticResource FlipButton}", (string?)flip.Attribute("Style"));
        Assert.Equal("{Binding Preview.HasBackFace, Converter={StaticResource BoolToVisibility}}", (string?)flip.Attribute("Visibility"));
    }

    [Fact]
    public void TheFlipButtonIsARoundButtonWithACenteredRefreshIcon()
    {
        var controls = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/Themes/Controls.xaml"));
        var style = Assert.Single(controls.Descendants(Presentation + "Style"),
            element => element.Attributes().Any(attribute => attribute.Name.LocalName == "Key" && attribute.Value == "FlipButton"));
        var setters = style.Elements(Presentation + "Setter").ToDictionary(setter => (string)setter.Attribute("Property")!, setter => (string?)setter.Attribute("Value"));

        // Refresh (U+E72C) from Segoe Fluent Icons: a symmetric glyph, centered in a 40 px circle with no padding.
        Assert.Equal("\uE72C", (string?)setters["Content"]);
        Assert.Equal("{StaticResource IconFont}", setters["FontFamily"]);
        Assert.Equal("0", setters["Padding"]);
        Assert.Equal("40", setters["Width"]);
        Assert.Equal("40", setters["Height"]);
        Assert.Equal("Center", setters["HorizontalContentAlignment"]);
        Assert.Equal("Center", setters["VerticalContentAlignment"]);
        Assert.Contains(style.Descendants(Presentation + "Border"), border => (string?)border.Attribute("CornerRadius") == "20");
    }
}
