using System.Globalization;
using System.Xml.Linq;
using CommanderDeckBuilder.Core;
using CommanderDeckBuilder.UI;

namespace CommanderDeckBuilder.Tests;

/// \brief Cards that changed since the last commit (new, moved, more or fewer copies, another printing) get a green look
/// in the deck view (round 4, R5; round 18, R4).
public sealed class NewCardHighlightTests
{
    private static readonly XNamespace Presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly OracleCard SolRingCard = new("Sol Ring", "Artifact", ColorIdentity.Parse(""));
    private static readonly CardSearchResult SolRing = Cards.Card("Sol Ring", "");
    private static readonly CardSearchResult Bolt = Cards.Card("Lightning Bolt", "R", "Instant");

    [Fact]
    public void NewCardsMovedCardsAndChangedCopiesOrPrintingsAreChangedButTagsAloneAreNot()
    {
        var deck = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));
        deck.AddCard("o-ring", "p-ring", DeckZone.Mainboard, oracleCard: SolRingCard);
        deck.AddCard("o-mountain", "p-mountain", DeckZone.Mainboard, oracleCard: Basic("Mountain"));
        deck.AddCard("o-swamp", "p-swamp", DeckZone.Mainboard, oracleCard: Basic("Swamp"));
        deck.AddCard("o-shock", "p-shock", DeckZone.Mainboard, oracleCard: Spell("Shock"));
        deck.AddCard("o-ponder", "p-ponder", DeckZone.Mainboard, oracleCard: Spell("Ponder"));
        deck.AddCard("o-opt", "p-opt", DeckZone.Mainboard, oracleCard: Spell("Opt"));
        var snapshot = DeckSnapshot.Of(deck);

        deck.IncrementCard("p-mountain");                                   // one more copy
        deck.MoveCard("p-shock", DeckZone.Sideboard);                       // moved
        deck.ChangePrinting("p-ponder", "p-ponder-2");                      // another printing
        deck.AddTag("p-opt", "#Cantrip");                                   // a tag only
        deck.AddCard("o-bolt", "p-bolt", DeckZone.Considering, oracleCard: Spell("Lightning Bolt"));  // new card

        var changed = snapshot.ChangedEntriesIn(deck).Select(entry => entry.SelectedPrintingScryfallId).Order(StringComparer.Ordinal);

        Assert.Equal(["p-bolt", "p-mountain", "p-ponder-2", "p-shock"], changed);
    }

    [Fact]
    public void FewerCopiesOfACardMakeItChangedAndTheCommanderNeverIs()
    {
        var deck = Deck.Create(new DeckCommander("Krenko, Mob Boss", ColorIdentity.Parse("R")));
        deck.AddCard("o-krenko", "p-krenko", DeckZone.Commander, oracleCard: new OracleCard("Krenko, Mob Boss", "Legendary Creature", ColorIdentity.Parse("R")));
        deck.AddCard("o-mountain", "p-mountain", DeckZone.Mainboard, oracleCard: Basic("Mountain"));
        deck.IncrementCard("p-mountain");
        var snapshot = DeckSnapshot.Of(deck);

        deck.DecrementCard("p-mountain");
        deck.ChangePrinting("p-krenko", "p-krenko-2", DeckZone.Commander);

        Assert.Equal(["p-mountain"], snapshot.ChangedEntriesIn(deck).Select(entry => entry.SelectedPrintingScryfallId));
    }

    [Fact]
    public async Task TheZonesKnowTheChangedCardsUntilTheyAreCommitted()
    {
        var (harness, main) = await DeckZonesViewModelTests.OpenDeckAsync();
        var changed = new List<string?>();
        main.Zones.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        DeckZonesViewModelTests.Add(harness, SolRing);
        DeckZonesViewModelTests.Add(harness, Bolt);

        Assert.True(main.Zones.ChangedEntries.SetEquals(harness.Session.Deck!.Entries.Where(entry => entry.Zone != DeckZone.Commander)));
        Assert.Equal(2, main.Zones.ChangedEntries.Count);
        Assert.Contains(nameof(main.Zones.ChangedEntries), changed);

        await harness.Session.CommitAsync("Add cards");
        Assert.Empty(main.Zones.ChangedEntries);

        var bolt = harness.Session.Deck.Entries.Single(entry => entry.CardName == "Lightning Bolt");
        main.Zones.MoveToSideboardCommand.Execute(bolt);

        Assert.Equal([bolt], main.Zones.ChangedEntries);
    }

    [Fact]
    public void TheConverterSaysWhetherTheCardIsInTheSet()
    {
        var converter = new SetContainsConverter();
        var bolt = new DeckCardEntry("o-bolt", "p-bolt", 1, DeckZone.Mainboard);
        var ring = new DeckCardEntry("o-ring", "p-ring", 1, DeckZone.Mainboard);
        IReadOnlySet<DeckCardEntry> entries = new HashSet<DeckCardEntry> { bolt };

        Assert.Equal(true, converter.Convert([bolt, entries], typeof(bool), null, CultureInfo.InvariantCulture));
        Assert.Equal(false, converter.Convert([ring, entries], typeof(bool), null, CultureInfo.InvariantCulture));
        Assert.Equal(false, converter.Convert([ring, null], typeof(bool), null, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void AChangedCardRowIsGreenWithThemeBrushes()
    {
        var view = XDocument.Load(XamlFiles.Path("src/CommanderDeckBuilder.UI/DeckBuilderView.xaml"));
        var template = view.Descendants(Presentation + "DataTemplate")
            .Single(element => element.Attributes().Any(attribute => attribute.Name.LocalName == "Key" && attribute.Value == "DeckEntryTemplate"));

        var trigger = template.Descendants(Presentation + "DataTrigger")
            .Single(candidate => candidate.Descendants(Presentation + "MultiBinding").Any(binding => (string?)binding.Attribute("Converter") == "{StaticResource SetContains}"));
        var bindings = trigger.Descendants(Presentation + "Binding").Select(binding => (string?)binding.Attribute("Path")).ToArray();
        var setters = trigger.Elements(Presentation + "Setter").Select(setter => ((string?)setter.Attribute("Property"), (string?)setter.Attribute("Value"))).ToArray();

        Assert.Equal([null, "Tag.Zones.ChangedEntries"], bindings);
        Assert.Contains(("Background", "{DynamicResource AddedBackgroundBrush}"), setters);
        Assert.Contains(("BorderBrush", "{DynamicResource AddedBrush}"), setters);
        Assert.Contains("AddedBackgroundBrush", BaseThemeService.ResourceKeys);
    }

    private static OracleCard Basic(string name) => new(name, $"Basic Land — {name}", ColorIdentity.Parse(""));

    private static OracleCard Spell(string name) => new(name, "Instant", ColorIdentity.Parse("R"));
}
