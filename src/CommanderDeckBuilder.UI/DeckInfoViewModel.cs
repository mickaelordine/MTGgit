using System.Globalization;
using CommanderDeckBuilder.Core;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CommanderDeckBuilder.UI;

/// \brief One slice of the color wheel.
/// \param Color W, U, B, R or G.
/// \param Name The color name.
/// \param Share The share of the colored pips (0…1).
/// \param PercentText The share as text ("83.3%").
public sealed record ColorSlice(char Color, string Name, double Share, string PercentText);

/// \brief One line of a mana chart: the cards of a color by mana value 0…7 and 8+ (the mana production has the lands first).
/// \param Color W, U, B, R, G, or C for the colorless cards.
/// \param Name The color name.
/// \param Counts The cards per column of the chart.
public sealed record ManaCurveSeries(char Color, string Name, IReadOnlyList<int> Counts);

/// \brief A choice of the land-drop selectors ("3 (Tipping Point)").
/// \param Value The number.
/// \param Label The text shown.
public sealed record LandOption(int Value, string Label);

/// \brief The Info section of the open deck: color wheel, curve per color, tipping point and land-drop odds.
public sealed partial class DeckInfoViewModel : ObservableObject
{
    private static readonly Dictionary<char, string> ColorNames = new()
    {
        ['W'] = "White", ['U'] = "Blue", ['B'] = "Black", ['R'] = "Red", ['G'] = "Green", [ManaCurveBucket.Colorless] = "Colorless",
    };

    private readonly DeckSession _session;
    private readonly ICardManaCostSource _manaCosts;
    private DeckManaProfile? _profile;
    private Guid? _profiledDeckId;
    private long _version;

    /// \brief Creates the section.
    /// \param session The open-deck session.
    /// \param manaCosts Gives the mana costs of the deck's cards.
    public DeckInfoViewModel(DeckSession session, ICardManaCostSource manaCosts)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(manaCosts);
        _session = session;
        _manaCosts = manaCosts;
        _session.Changed += (_, _) => Update = RefreshAsync();
        Update = RefreshAsync();
    }

    /// \brief Gets the section name shown in the switcher.
    public string Name => "Info";

    /// \brief Gets the switcher tool tip.
    public string Title => "Colors, mana curve and land-drop odds of the deck";

    /// \brief Gets no card count: the switcher shows no badge for this section.
    public int? CardCount => null;

    /// \brief Gets the latest refresh (the mana costs are read from the catalog).
    public Task Update { get; private set; }

    /// \brief Gets the labels of the curve's mana values.
    public IReadOnlyList<string> CurveLabels { get; } =
        Enumerable.Range(0, DeckManaProfile.CurveTop).Select(value => value.ToString(CultureInfo.InvariantCulture)).Append($"{DeckManaProfile.CurveTop}+").ToArray();

    /// \brief Gets the labels of the mana production: the lands, then the curve's mana values.
    public IReadOnlyList<string> ProductionLabels => ["Lands", .. CurveLabels];

    /// \brief Gets the choices of the missing-drops and excess-lands selectors.
    public IReadOnlyList<int> CountOptions { get; } = [1, 2, 3, 4];

    /// \brief Gets the slices of the color wheel (WUBRG order).
    [ObservableProperty]
    private IReadOnlyList<ColorSlice> _colorSlices = [];

    /// \brief Gets the curve lines: one per color of the cards, then the colorless cards.
    [ObservableProperty]
    private IReadOnlyList<ManaCurveSeries> _curveSeries = [];

    /// \brief Gets the mana production lines: one per color the Mainboard can produce, the total in the name ("Green (12)").
    [ObservableProperty]
    private IReadOnlyList<ManaCurveSeries> _productionSeries = [];

    /// \brief Gets the tipping point (median mana value of the nonland cards).
    [ObservableProperty]
    private int _tippingPoint = 1;

    /// \brief Gets the average mana value of the nonland cards ("3.00").
    [ObservableProperty]
    private string _averageManaValueText = "0.00";

    /// \brief Gets the lands of the library ("36 lands in 99 cards").
    [ObservableProperty]
    private string _landsText = string.Empty;

    /// \brief Gets the choices of the lands / turn selectors, the tipping point and the average named.
    [ObservableProperty]
    private IReadOnlyList<LandOption> _landOptions = [];

    /// \brief Gets or sets the land drops missed that count as a screw.
    [ObservableProperty]
    private int _missingDrops = 2;

    /// \brief Gets or sets the lands to play before the screw is decided.
    [ObservableProperty]
    private int _screwLands = 1;

    /// \brief Gets or sets the lands too many in hand that count as a flood.
    [ObservableProperty]
    private int _excessLands = 2;

    /// \brief Gets or sets the turn the flood is decided.
    [ObservableProperty]
    private int _floodTurn = 1;

    /// \brief Gets the mana screw chance ("70.1%").
    [ObservableProperty]
    private string _screwText = "0.0%";

    /// \brief Gets the mana flood chance.
    [ObservableProperty]
    private string _floodText = "0.0%";

    /// \brief Gets the sweet spot chance.
    [ObservableProperty]
    private string _sweetSpotText = "0.0%";

    /// \brief Gets what the sweet spot means with the current selections.
    [ObservableProperty]
    private string _sweetSpotDescription = string.Empty;

    partial void OnMissingDropsChanged(int value) => RefreshOdds();

    partial void OnScrewLandsChanged(int value) => RefreshOdds();

    partial void OnExcessLandsChanged(int value) => RefreshOdds();

    partial void OnFloodTurnChanged(int value) => RefreshOdds();

    /// \brief Reads the catalog again: a sync may have updated it since the last change of the deck.
    public void Refresh() => Update = RefreshAsync();

    private async Task RefreshAsync()
    {
        var version = ++_version;
        if (_session.Deck is not { } deck)
        {
            return;
        }

        var oracleIds = deck.Entries.Select(entry => entry.OracleId).Distinct(StringComparer.Ordinal).ToArray();
        var costs = await _manaCosts.GetManaCostsAsync(oracleIds);
        var producedMana = await _manaCosts.GetProducedManaAsync(oracleIds);
        if (version != _version || !ReferenceEquals(deck, _session.Deck))
        {
            return;
        }

        ProductionSeries = ManaProduction.Of(deck, producedMana)
            .Select(line => new ManaCurveSeries(line.Color, $"{ColorNames[line.Color]} ({line.Total})", line.Sources))
            .ToArray();
        Show(DeckManaProfile.Of(deck, costs), _session.DeckId);
    }

    private void Show(DeckManaProfile profile, Guid? deckId)
    {
        _profile = profile;
        ColorSlices = profile.ColorShares
            .Select(share => new ColorSlice(share.Color, ColorNames[share.Color], share.Share, Percent(share.Share)))
            .ToArray();
        CurveSeries = ManaCurveSeriesOf(profile);
        var previousTippingPoint = TippingPoint;
        TippingPoint = profile.TippingPoint;
        AverageManaValueText = profile.AverageManaValue.ToString("0.00", CultureInfo.InvariantCulture);
        LandsText = $"{profile.Lands} land{(profile.Lands == 1 ? string.Empty : "s")} in {profile.LibrarySize} card{(profile.LibrarySize == 1 ? string.Empty : "s")}";
        var average = (int)Math.Round(profile.AverageManaValue, MidpointRounding.AwayFromZero);
        LandOptions = Enumerable.Range(1, DeckManaProfile.CurveTop)
            .Select(value => new LandOption(value, value.ToString(CultureInfo.InvariantCulture)
                + (value == profile.TippingPoint ? " (Tipping Point)" : string.Empty)
                + (value == average ? " (Avg. CMC)" : string.Empty)))
            .ToArray();
        // A selector left on the tipping point follows it; one the user changed stays (until another deck opens).
        var anotherDeck = deckId != _profiledDeckId;
        _profiledDeckId = deckId;
        if (anotherDeck || ScrewLands == previousTippingPoint)
        {
            ScrewLands = profile.TippingPoint;
        }

        if (anotherDeck || FloodTurn == previousTippingPoint)
        {
            FloodTurn = profile.TippingPoint;
        }

        RefreshOdds();
    }

    private static ManaCurveSeries[] ManaCurveSeriesOf(DeckManaProfile profile) =>
        (ManaPips.Wubrg + ManaCurveBucket.Colorless)
            .Select(color => new ManaCurveSeries(color, ColorNames[color], profile.Curve.Select(bucket => bucket.Count(color)).ToArray()))
            .Where(series => series.Counts.Any(count => count > 0))
            .ToArray();

    private void RefreshOdds()
    {
        if (_profile is not { } profile)
        {
            return;
        }

        var odds = LandDropOdds.Of(profile.LibrarySize, profile.Lands, MissingDrops, ScrewLands, ExcessLands, FloodTurn);
        ScrewText = Percent(odds.Screw);
        FloodText = Percent(odds.Flood);
        SweetSpotText = Percent(odds.SweetSpot);
        SweetSpotDescription = $"Based on your selections that means drawing {ScrewLands} or more lands in the first {ScrewLands + MissingDrops - 1} turns. "
            + $"In addition to drawing no more than {FloodTurn + ExcessLands - 1} lands in your first {FloodTurn} turns.";
    }

    private static string Percent(double share) => (share * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";
}
