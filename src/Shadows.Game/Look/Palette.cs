using Microsoft.Xna.Framework;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Game.Look;

/// <summary>The colours of one dimension, read straight off its dials. A click moves each a little way along its ramp, and every ramp goes round in a circle as its dial does.</summary>
internal readonly record struct Palette(
    Color SkyTop, Color SkyLow, Color Daylight, Color Haze, float HazeDepth, float Stars,
    Color Grass, Color Leaf, Color Earth, Color Rock, Color DeepRock, Color Water)
{
    // From noon by way of sunset to no light at all, and by way of sunrise back to noon.
    private static readonly Color[] SkyTops = Ramp("4e9ad8 4a86cc 4c4c92 221e4e 04050c 0c1534 3e5a9e 5a9cd8");
    private static readonly Color[] SkyLows = Ramp("d8eef4 f4e6be ffa468 6e4a80 0c0e1c 24385e f4a8a4 f6dccc");
    private static readonly Color[] Days = Ramp("ffffff fff2d8 f0b494 7872a4 2a304e 4a5c90 d8aabc fff0e6");
    private static readonly Color[] Grasses = Ramp("6aa84a 4aa05e 3a9a7e 3a94a4 3e7cb4 5a62bc 704ea8 5e4680 423e4e 623844 923a4a b8503e d07a3a d8a63e c8c064 9cb452");
    private static readonly Color[] Stones = Ramp("8a8c94 7a8494 6c7c8e 5e7282 5e7a72 6c7a5c 5c5e56 44424c 302e3a 46323e 6c4044 8e5048 a86c52 a88c6c b8aa8c a4a29c");

    public static Palette Of(DimensionId id)
    {
        var night = id.Nearness(Dial.Light, DimensionId.HalfWay);
        var thick = Math.Max(0, (id.Nearness(Dial.Air, 9) - 0.25f) / 0.75f);
        var (low, day) = (On(SkyLows, id, Dial.Light), On(Days, id, Dial.Light));
        var haze = Color.Lerp(low, day, 0.35f);
        var (grass, rock) = (On(Grasses, id, Dial.Grass), On(Stones, id, Dial.Stone));
        var leaf = Land.TreesOf(id) switch
        {
            0 => Color.Lerp(grass, new Color(70, 120, 50), 0.35f),
            1 => Color.Lerp(grass, new Color(24, 66, 56), 0.55f),
            2 => new Color(120, 96, 84),
            3 => Color.Lerp(new Color(grass.B, grass.R, grass.G), new Color(214, 96, 84), 0.45f),
            _ => Color.Lerp(grass, new Color(200, 236, 255), 0.65f),
        };
        return new Palette(
            Color.Lerp(On(SkyTops, id, Dial.Light), haze, thick * 0.75f), low, day, haze, thick,
            Math.Clamp((night - 0.5f) / 0.25f, 0, 1),
            grass, leaf,
            Color.Lerp(new Color(134, 94, 62), rock, 0.18f + 0.25f * (1 - id.Nearness(Dial.Soil, 2))),
            rock, Color.Lerp(rock, new Color(34, 32, 56), 0.5f),
            Color.Lerp(new Color(52, 116, 180), grass, 0.22f));
    }

    public static Palette Mix(in Palette a, in Palette b, float t) => new(
        Color.Lerp(a.SkyTop, b.SkyTop, t), Color.Lerp(a.SkyLow, b.SkyLow, t), Color.Lerp(a.Daylight, b.Daylight, t),
        Color.Lerp(a.Haze, b.Haze, t), MathHelper.Lerp(a.HazeDepth, b.HazeDepth, t), MathHelper.Lerp(a.Stars, b.Stars, t),
        Color.Lerp(a.Grass, b.Grass, t), Color.Lerp(a.Leaf, b.Leaf, t), Color.Lerp(a.Earth, b.Earth, t),
        Color.Lerp(a.Rock, b.Rock, t), Color.Lerp(a.DeepRock, b.DeepRock, t), Color.Lerp(a.Water, b.Water, t));

    private static Color On(Color[] ramp, DimensionId id, Dial dial)
    {
        var at = id[dial] * ramp.Length / (float)DimensionId.Notches;
        return Color.Lerp(ramp[(int)at], ramp[((int)at + 1) % ramp.Length], at - (int)at);
    }

    private static Color[] Ramp(string hex) => [.. hex.Split(' ').Select(h => Convert.ToInt32(h, 16)).Select(v => new Color(v >> 16, v >> 8 & 255, v & 255))];
}
