using Microsoft.Xna.Framework;
using Shadows.Core.Dimensions;

namespace Shadows.Game.Look;

/// <summary>The colours of one dimension, read straight off its dials. A click moves each a little way along its ramp.</summary>
internal readonly record struct Palette(
    Color SkyTop, Color SkyLow, Color Daylight, Color Haze, float HazeDepth, float Stars,
    Color Grass, Color Leaf, Color Earth, Color Rock, Color DeepRock, Color Water)
{
    private static readonly Color[] SkyTops = Ramp("5aa4d8 4a86cc 4a62a8 4a3c78 2a2456 10142e 070a1a");
    private static readonly Color[] SkyLows = Ramp("dceef0 f2e6c0 ffc27a f08a6a 9a5c86 2e3a66 141c38");
    private static readonly Color[] Days = Ramp("ffffff fff4dc ffdcb0 e8a898 9a88b8 5a6ca8 40507e");
    private static readonly Color[] Grasses = Ramp("6aa84a 4aa05e 3a9a86 3e86a8 5a6cba 8a5ab4 b04e8c c2504e d07a3a d8a63e c8c064 9cb452");
    private static readonly Color[] Stones = Ramp("8a8c94 7a8494 92867a a88c6c a46a56 7a5a5e 5c5a6a 5e6e6c 8a9a92 b4b2a8");

    public static Palette Of(DimensionId id)
    {
        var light = id.Share(Dial.Light);
        var thick = 1 - Math.Min(1, id.Share(Dial.Air) / 0.5f);
        var low = On(SkyLows, light);
        var haze = Color.Lerp(low, On(Days, light), 0.35f);
        var grass = On(Grasses, id.Share(Dial.Grass));
        var rock = On(Stones, id.Share(Dial.Stone));
        var leaf = (id.Share(Dial.Trees) * 4) switch
        {
            < 0.5f => Color.Lerp(grass, new Color(70, 120, 50), 0.35f),
            < 1.5f => Color.Lerp(grass, new Color(24, 66, 56), 0.55f),
            < 2.5f => new Color(120, 96, 84),
            < 3.5f => Color.Lerp(new Color(grass.B, grass.R, grass.G), new Color(214, 96, 84), 0.45f),
            _ => Color.Lerp(grass, new Color(200, 236, 255), 0.65f),
        };
        return new Palette(
            Color.Lerp(On(SkyTops, light), haze, thick * 0.75f), low, On(Days, light), haze, thick,
            Math.Clamp((light - 0.6f) / 0.3f, 0, 1),
            grass, leaf,
            Color.Lerp(new Color(134, 94, 62), rock, 0.18f + 0.25f * (1 - id.Share(Dial.Soil))),
            rock, Color.Lerp(rock, new Color(34, 32, 56), 0.5f),
            Color.Lerp(new Color(52, 116, 180), grass, 0.22f));
    }

    public static Palette Mix(in Palette a, in Palette b, float t) => new(
        Color.Lerp(a.SkyTop, b.SkyTop, t), Color.Lerp(a.SkyLow, b.SkyLow, t), Color.Lerp(a.Daylight, b.Daylight, t),
        Color.Lerp(a.Haze, b.Haze, t), MathHelper.Lerp(a.HazeDepth, b.HazeDepth, t), MathHelper.Lerp(a.Stars, b.Stars, t),
        Color.Lerp(a.Grass, b.Grass, t), Color.Lerp(a.Leaf, b.Leaf, t), Color.Lerp(a.Earth, b.Earth, t),
        Color.Lerp(a.Rock, b.Rock, t), Color.Lerp(a.DeepRock, b.DeepRock, t), Color.Lerp(a.Water, b.Water, t));

    private static Color On(Color[] ramp, float share)
    {
        var at = Math.Clamp(share, 0, 1) * (ramp.Length - 1);
        var n = Math.Min((int)at, ramp.Length - 2);
        return Color.Lerp(ramp[n], ramp[n + 1], at - n);
    }

    private static Color[] Ramp(string hex) => [.. hex.Split(' ').Select(h => Convert.ToInt32(h, 16)).Select(v => new Color(v >> 16, v >> 8 & 255, v & 255))];
}

/// <summary>What each notch of each dial is called.</summary>
internal static class DialWords
{
    private static readonly string[][] Words =
    [
        ["high noon", "noon", "bright day", "afternoon", "late sun", "golden hour", "low sun", "sunset", "afterglow", "dusk", "violet dusk", "nightfall", "moonrise", "moonlight", "deep night", "starlight"],
        ["blind haze", "thick haze", "thick haze", "haze", "haze", "thin haze", "thin haze", "clear", "clear", "clear", "light air", "light air", "few islands", "islands", "many islands", "drifting land"],
        ["green", "spring green", "jade", "teal", "sea blue", "blue", "indigo", "violet", "plum", "rose", "crimson", "rust", "amber", "gold", "straw", "olive"],
        ["oak", "oak", "oak", "oak and pine", "pine", "pine", "pine and bare", "bare", "bare", "bare and cap", "cap", "cap", "cap and crystal", "crystal", "crystal", "crystal"],
        ["open plain", "open plain", "lone trees", "lone trees", "scattered", "scattered", "copses", "copses", "light wood", "light wood", "woodland", "woodland", "forest", "forest", "deep forest", "wildwood"],
        ["flat", "nearly flat", "rolling", "rolling", "low hills", "low hills", "hills", "hills", "high hills", "high hills", "uplands", "uplands", "mountains", "mountains", "great peaks", "roof of the world"],
        ["smooth", "smooth", "soft", "soft", "uneven", "uneven", "rough", "rough", "ledges", "ledges", "bluffs", "bluffs", "cliffs", "cliffs", "overhangs", "shattered"],
        ["solid", "solid", "few caves", "few caves", "some caves", "some caves", "caves", "caves", "many caves", "many caves", "warrens", "warrens", "great halls", "great halls", "hollow", "honeycomb"],
        ["desert", "desert", "dry", "dry", "ponds", "ponds", "pools", "pools", "lakes", "lakes", "wide lakes", "wide lakes", "inlets", "inlets", "drowned", "sea"],
        ["bare rock", "bare rock", "thin", "thin", "shallow", "shallow", "fair", "fair", "good", "good", "rich", "rich", "deep", "deep", "very deep", "bottomless"],
        ["slate", "blue slate", "blue slate", "greystone", "sandstone", "sandstone", "red rock", "red rock", "porphyry", "basalt", "basalt", "greenstone", "greenstone", "pale stone", "limestone", "marble"],
        ["coal", "coal", "coal and copper", "copper", "copper", "copper and iron", "iron", "iron", "iron and silver", "silver", "silver", "silver and gold", "gold", "gold", "gold and crystal", "crystal"],
    ];

    public static string Of(Dial dial, int notch) => Words[(int)dial][notch];
}
