namespace CommanderDeckBuilder.Core;

/// \brief Names the 32 Magic color identities (mono colors, guilds, shards, wedges, four-color nephilim names).
public static class ColorIdentityName
{
    private static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [""] = "Colorless",
        ["W"] = "White",
        ["U"] = "Blue",
        ["B"] = "Black",
        ["R"] = "Red",
        ["G"] = "Green",
        ["WU"] = "Azorius",
        ["UB"] = "Dimir",
        ["BR"] = "Rakdos",
        ["RG"] = "Gruul",
        ["WG"] = "Selesnya",
        ["WB"] = "Orzhov",
        ["UR"] = "Izzet",
        ["BG"] = "Golgari",
        ["WR"] = "Boros",
        ["UG"] = "Simic",
        ["WUB"] = "Esper",
        ["UBR"] = "Grixis",
        ["BRG"] = "Jund",
        ["WRG"] = "Naya",
        ["WUG"] = "Bant",
        ["WBG"] = "Abzan",
        ["WUR"] = "Jeskai",
        ["UBG"] = "Sultai",
        ["WBR"] = "Mardu",
        ["URG"] = "Temur",
        ["UBRG"] = "Glint",
        ["WBRG"] = "Dune",
        ["WURG"] = "Ink",
        ["WUBG"] = "Witch",
        ["WUBR"] = "Yore",
        ["WUBRG"] = "Five-Color",
    };

    /// \brief Gets the community name of a color identity.
    /// \param identity The color identity to name.
    /// \return The name, e.g. "Azorius" for W,U or "Colorless" for an empty identity.
    public static string For(ColorIdentity identity) =>
        Names[string.Concat(identity.ColorsInWubrgOrder())];
}
