using CommanderDeckBuilder.Core;

namespace CommanderDeckBuilder.Tests;

public sealed class ColorIdentityNameTests
{
    [Theory]
    [InlineData("W,U", "Azorius")]
    [InlineData("U,W", "Azorius")]
    [InlineData("B,R,G", "Jund")]
    [InlineData("W,U,B,R,G", "Five-Color")]
    [InlineData("", "Colorless")]
    [InlineData("C", "Colorless")]
    [InlineData("W", "White")]
    [InlineData("W,U,B,G", "Witch")]
    public void IdentityIsNamedAfterItsGuildShardWedgeOrNephilim(string identity, string expected)
    {
        Assert.Equal(expected, ColorIdentityName.For(ColorIdentity.Parse(identity)));
    }

    [Fact]
    public void EveryOneOfTheThirtyTwoIdentitiesHasItsOwnName()
    {
        var names = AllIdentities().Select(ColorIdentityName.For).ToArray();

        Assert.Equal(32, names.Length);
        Assert.Equal(32, names.Distinct(StringComparer.Ordinal).Count());
        Assert.DoesNotContain(names, string.IsNullOrWhiteSpace);
    }

    internal static IEnumerable<ColorIdentity> AllIdentities()
    {
        const string colors = "WUBRG";
        for (var mask = 0; mask < 32; mask++)
        {
            yield return ColorIdentity.From(colors.Where((_, index) => (mask & (1 << index)) != 0));
        }
    }
}
