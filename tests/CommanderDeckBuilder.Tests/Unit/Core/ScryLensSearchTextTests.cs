using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

/// \brief The search syntax of ScryLens's site, read and written (ScryLens, slice 7).
public sealed class ScryLensSearchTextTests
{
    // Suite: reading
    [Fact]
    public void PlainWordsAreTheConcept()
    {
        var search = ScryLensSearchText.Parse("  whenever you draw   your second card ");

        Assert.Equal("whenever you draw your second card", search.Concept);
        Assert.True(search.UsesDeck);
        Assert.Empty(search.Unknown);
    }

    [Fact]
    public void OperatorsAndWordsCanBeMixed()
    {
        var search = ScryLensSearchText.Parse("t:creature draw otag:Draw-Engine mv<=3 -otag:tutor cards eur<=5 -is:gamechanger");

        Assert.Equal("draw cards", search.Concept);
        Assert.Equal("creature", search.Type);
        Assert.Equal(["draw-engine"], search.Tags);
        Assert.Equal(["tutor"], search.NotTags);
        Assert.Equal((3m, 5m), (search.ManaValueMax, search.EurMax));
        Assert.True(search.NoGameChangers);
    }

    [Theory]
    [InlineData("mv<=3", null, 3)]
    [InlineData("mv<3", null, 2)]
    [InlineData("cmc>=3", 3, null)]
    [InlineData("mv>3", 4, null)]
    [InlineData("mv=3", 3, 3)]
    [InlineData("mv:3", 3, 3)]
    public void ComparisonsBecomeARange(string text, int? minimum, int? maximum)
    {
        var search = ScryLensSearchText.Parse(text);

        Assert.Equal(((decimal?)minimum, (decimal?)maximum), (search.ManaValueMin, search.ManaValueMax));
    }

    [Fact]
    public void AStrictPriceIsACentAway()
    {
        var search = ScryLensSearchText.Parse("usd<5 eur>1.50");

        Assert.Equal((4.99m, 1.51m), (search.UsdMax, search.EurMin));
    }

    [Fact]
    public void AlternativeTagsAreAGroup()
    {
        var search = ScryLensSearchText.Parse("(otag:treasure OR otag:ramp) cheap");

        Assert.Equal(["treasure", "ramp"], Assert.Single(search.AnyTags));
        Assert.Equal("cheap", search.Concept);
    }

    [Fact]
    public void SimilarCardsAreNamedWithOrWithoutQuotes()
    {
        var search = ScryLensSearchText.Parse("similar:\"Krenko, Mob Boss\" like:Trouble in Pairs mv<=3");

        Assert.Equal(["Krenko, Mob Boss", "Trouble in Pairs"], search.Like);
        Assert.Equal(3, search.ManaValueMax);
        Assert.Equal(string.Empty, search.Concept);
    }

    [Fact]
    public void RulesTextIsLookedForAsWordsOrAsAPattern()
    {
        var search = ScryLensSearchText.Parse("o:\"second card\" o:flying o:/draw (two|three) cards/ -o:\"enters tapped\"");

        Assert.Equal(["second card", "flying"], search.OracleTexts);
        Assert.Equal("draw (two|three) cards", search.OraclePattern);
        Assert.Equal(["enters tapped"], search.NotOracleTexts);
    }

    [Theory]
    [InlineData("c:u", "u", ScryLensColorMatch.AtLeast)]
    [InlineData("c=ub", "ub", ScryLensColorMatch.Exactly)]
    [InlineData("c<=esper", "esper", ScryLensColorMatch.AtMost)]
    public void ColorsAreComparedAsAsked(string text, string colors, ScryLensColorMatch match)
    {
        var search = ScryLensSearchText.Parse(text);

        Assert.Equal((colors, match), (search.Colors, search.ColorMatch));
    }

    [Fact]
    public void TheOtherOperatorsAreRead()
    {
        var search = ScryLensSearchText.Parse("id<=ub r>=rare -r:common pow>=4 tou>=5 name:\"Mob Boss\" trigger:opponent date>=2025 is:firstprint -is:combo -t:instant include:lands deck:off sort:newest");

        Assert.Equal(("ub", ScryLensColorMatch.AtMost), (search.Identity, search.IdentityMatch));
        Assert.Equal(["rare", "mythic"], search.Rarities);
        Assert.Equal(["common"], search.NotRarities);
        Assert.Equal((4m, 5m, "Mob Boss", "opponent"), (search.PowerMin, search.ToughnessMin, search.Name, search.Trigger));
        Assert.Equal(new DateOnly(2025, 1, 1), search.ReleasedFrom);
        Assert.True(search.NewOnly && search.NoTwoCardCombos && search.IncludesLands && !search.UsesDeck);
        Assert.Equal(["instant"], search.NotTypes);
        Assert.Equal(ScryLensOrder.Newest, search.Order);
        Assert.Empty(search.Unknown);
    }

    [Fact]
    public void WhatIsNotUnderstoodIsToldAndNotSearchedAsWords()
    {
        var search = ScryLensSearchText.Parse("draw edhrec:commander mv<=three is:gamechanger");

        Assert.Equal("draw", search.Concept);
        Assert.Equal(["edhrec:commander", "mv<=three", "is:gamechanger"], search.Unknown);
    }

    [Fact]
    public void LandsAreLeftOutAlready() => Assert.Equal(string.Empty, ScryLensSearchText.Format(ScryLensSearchText.Parse("-t:land")));

    // Suite: writing (the filter controls edit the text)
    [Theory]
    [InlineData("")]
    [InlineData("draw engine")]
    [InlineData("similar:\"Krenko, Mob Boss\" t:creature -t:artifact mv>=1 mv<=3 eur<=4.99 usd=2")]
    [InlineData("c=ub id<=esper r:rare -r:mythic pow>=4 pow<=6 tou>=5")]
    [InlineData("otag:draw-engine (otag:a OR otag:b) -otag:tutor name:Krenko")]
    [InlineData("o:\"second card\" o:/a\\/b (c|d)/ -o:\"enters tapped\" trigger:you date>=2025-03-01")]
    [InlineData("include:lands is:firstprint -is:gamechanger -is:combo deck:off sort:eur draw edhrec:commander")]
    public void ASearchIsWrittenAsItWasRead(string text) => Assert.Equal(text, ScryLensSearchText.Format(ScryLensSearchText.Parse(text)));
}
