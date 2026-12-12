using System.Globalization;
using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Cards that are not in the last commit get a green look in the deck view (round 4, R5).
public sealed class NewCardHighlightTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly OracleCard SolRingCard = new("Sol Ring", "Artifact", ColorIdentity.Parse(""));
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");
    private static readonly CardSearchResult Bolt = Cards.Card("Lightning Bolt", "R", "Instant");

    [Fact]
    public void ACardMissingFromTheSnapshotIsNewButMoreCopiesOfAnOldCardAreNot()
    {
        var deck = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));
        deck.AddCard("o-ring", "p-ring", DeckZone.Mainboard, oracleCard: SolRingCard);
        var snapshot = DeckSnapshot.Of(deck);
        deck.IncrementCard("p-ring");
        deck.AddCard("o-ring", "p-ring", DeckZone.Sideboard, oracleCard: SolRingCard);
        deck.AddCard("o-bolt", "p-bolt", DeckZone.Considering, oracleCard: new OracleCard("Lightning Bolt", "Instant", ColorIdentity.Parse("R")));

        Assert.Equal(["o-bolt"], snapshot.NewCardsIn(deck));
    }

    [Fact]
    public async Task TheZonesKnowTheNewCardsUntilTheyAreCommitted()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        var changed = new List<string?>();
        main.Zones.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        DeckZonesViewModelTests.Add(harness, SolRing);
        DeckZonesViewModelTests.Add(harness, Bolt);

        Assert.Equal(new[] { SolRing.OracleId, Bolt.OracleId }.Order(StringComparer.Ordinal), main.Zones.NewCardIds.Order(StringComparer.Ordinal));
        Assert.Contains(nameof(main.Zones.NewCardIds), changed);

        await harness.Session.CommitAsync("Add cards");

        Assert.Empty(main.Zones.NewCardIds);
    }

    [Fact]
    public void TheConverterSaysWhetherTheCardIsInTheSet()
    {
        var converter = new SetContainsConverter();
        IReadOnlySet<string> ids = new HashSet<string> { "o-bolt" };

        Assert.Equal(true, converter.Convert(["o-bolt", ids], typeof(bool), null, CultureInfo.InvariantCulture));
        Assert.Equal(false, converter.Convert(["o-ring", ids], typeof(bool), null, CultureInfo.InvariantCulture));
        Assert.Equal(false, converter.Convert(["o-ring", null], typeof(bool), null, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void ANewCardRowIsGreenWithThemeBrushes()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));
        var template = view.Descendants(Presentation + "DataTemplate")
            .Single(element => element.Attributes().Any(attribute => attribute.Name.LocalName == "Key" && attribute.Value == "DeckEntryTemplate"));

        var trigger = template.Descendants(Presentation + "DataTrigger")
            .Single(candidate => candidate.Descendants(Presentation + "MultiBinding").Any(binding => (string?)binding.Attribute("Converter") == "{StaticResource SetContains}"));
        var bindings = trigger.Descendants(Presentation + "Binding").Select(binding => (string?)binding.Attribute("Path")).ToArray();
        var setters = trigger.Elements(Presentation + "Setter").Select(setter => ((string?)setter.Attribute("Property"), (string?)setter.Attribute("Value"))).ToArray();

        Assert.Equal(["OracleId", "Tag.Zones.NewCardIds"], bindings);
        Assert.Contains(("Background", "{DynamicResource AddedBackgroundBrush}"), setters);
        Assert.Contains(("BorderBrush", "{DynamicResource AddedBrush}"), setters);
        Assert.Contains("AddedBackgroundBrush", BaseThemeService.ResourceKeys);
    }
}
