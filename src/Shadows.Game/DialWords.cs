using Shadows.Core.Dimensions;

namespace Shadows.Game;

/// <summary>What each notch of each dial is called, clockwise from the top.</summary>
internal static class DialWords
{
    private static readonly string[][] Words =
    [
        ["noon", "midday", "afternoon", "golden hour", "sunset", "dusk", "nightfall", "deep night", "no light at all", "black night", "starlight", "first light", "sunrise", "early morning", "morning", "bright day"],
        ["clear", "a few islands", "islands", "many islands", "drifting land", "islands in mist", "islands in haze", "thick haze", "thick haze", "blind haze", "thick haze", "haze", "haze", "thin haze", "a little mist", "clear"],
        ["green", "spring green", "jade", "teal", "blue", "indigo", "violet", "dark violet", "ash", "dead rose", "crimson", "rust", "amber", "gold", "straw", "olive"],
        ["oak", "oak, some pine", "pine, some oak", "pine", "pine, some bare", "bare and pine", "bare", "bare, some cap", "cap and bare", "cap", "cap", "cap and crystal", "crystal, some cap", "crystal", "crystal, some oak", "oak, some crystal"],
        ["copses", "light wood", "woodland", "forest", "deep forest", "wildwood", "deep forest", "forest", "woodland", "light wood", "copses", "scattered", "lone trees", "open plain", "lone trees", "scattered"],
        ["low hills", "hills", "high hills", "uplands", "mountains", "great peaks", "roof of the world", "great peaks", "mountains", "uplands", "high hills", "hills", "low hills", "rolling", "flat", "rolling"],
        ["soft", "smooth", "soft", "uneven", "rough", "ledges", "bluffs", "cliffs", "overhangs", "shattered", "overhangs", "cliffs", "bluffs", "ledges", "rough", "uneven"],
        ["caves", "many caves", "warrens", "great halls", "hollow", "honeycomb", "hollow", "great halls", "warrens", "many caves", "caves", "some caves", "few caves", "solid", "few caves", "some caves"],
        ["lakes", "pools", "ponds", "dry", "desert", "dry", "ponds", "pools", "lakes", "wide lakes", "inlets", "drowned", "sea", "drowned", "inlets", "wide lakes"],
        ["deep", "very deep", "bottomless", "very deep", "deep", "rich", "good", "fair", "shallow", "thin", "bare rock", "thin", "shallow", "fair", "good", "rich"],
        ["greystone", "blue slate", "slate", "dark slate", "greenstone", "moss stone", "basalt", "black basalt", "black glass", "black porphyry", "porphyry", "red rock", "red sandstone", "sandstone", "limestone", "pale stone"],
        ["coal and copper", "copper", "copper and iron", "iron", "iron and silver", "silver", "silver and gold", "gold", "gold and crystal", "gold", "silver and gold", "silver", "iron and silver", "iron", "copper and iron", "copper"],
    ];

    public static string Of(Dial dial, int notch) => Words[(int)dial][notch & (DimensionId.Notches - 1)];

    /// <summary>The number on the dial. The town is at 1 on all of them, and half way round is 9.</summary>
    public static int Number(int notch) => (notch & (DimensionId.Notches - 1)) + 1;

    /// <summary>A whole combination, as anyone would read it off the dials.</summary>
    public static string Of(DimensionId id) => string.Join('-', Enumerable.Range(0, DimensionId.Dials).Select(d => Number(id[(Dial)d])));
}
