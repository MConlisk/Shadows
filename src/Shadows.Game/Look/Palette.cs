using Microsoft.Xna.Framework;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>
/// The colours of one kind of country in one dimension. Most are read straight off its dials: a click moves each a little way
/// along its ramp, and every ramp goes round in a circle as its dial does. The kind of country leans them one way or another.
/// </summary>
internal readonly record struct Palette(
    Color SkyTop, Color SkyLow, Color Daylight, Color Haze, float HazeDepth, float Stars,
    Color Grass, Color Earth, Color Rock, Color DeepRock, Color Water, float Woods)
{
    /// <summary>Which way a kind of country leans the colours of whatever dimension it is in, and how far.</summary>
    /// <param name="Haze">How much there is in the air whatever the dimension, 0 to 1.</param>
    /// <param name="Woods">How much of what is far off is trees, 0 to 1.</param>
    private readonly record struct Lean(Color Sky, float OfSky, Color Grass, float OfGrass, float Haze = 0, float Woods = 1);

    // From noon by way of sunset to no light at all, and by way of sunrise back to noon.
    private static readonly Color[] SkyTops = Ramp("4e9ad8 4a86cc 4c4c92 221e4e 04050c 0c1534 3e5a9e 5a9cd8");
    private static readonly Color[] SkyLows = Ramp("d8eef4 f4e6be ffa468 6e4a80 0c0e1c 24385e f4a8a4 f6dccc");
    private static readonly Color[] Days = Ramp("ffffff fff2d8 f0b494 7872a4 2a304e 4a5c90 d8aabc fff0e6");
    private static readonly Color[] Grasses = Ramp("6aa84a 4aa05e 3a9a7e 3a94a4 3e7cb4 5a62bc 704ea8 5e4680 423e4e 623844 923a4a b8503e d07a3a d8a63e c8c064 9cb452");
    private static readonly Color[] Stones = Ramp("8a8c94 7a8494 6c7c8e 5e7282 5e7a72 6c7a5c 5c5e56 44424c 302e3a 46323e 6c4044 8e5048 a86c52 a88c6c b8aa8c a4a29c");

    private static readonly Lean[] Leans =
    [
        new(default, 0, default, 0),
        new(new Color(96, 132, 104), 0.12f, new Color(44, 82, 40), 0.24f),
        new(new Color(244, 196, 130), 0.38f, new Color(190, 176, 92), 0.55f, 0.16f, 0),
        new(new Color(120, 136, 104), 0.34f, new Color(104, 104, 48), 0.38f, 0.34f),
        new(new Color(196, 214, 232), 0.18f, new Color(132, 150, 118), 0.26f),
        new(new Color(222, 234, 246), 0.42f, new Color(196, 214, 224), 0.55f, 0.2f),
        new(new Color(120, 84, 160), 0.32f, new Color(92, 62, 128), 0.42f, 0.18f),
        new(new Color(108, 62, 54), 0.46f, new Color(70, 60, 58), 0.6f, 0.3f, 0.5f),
        new(new Color(140, 214, 232), 0.24f, new Color(84, 164, 172), 0.38f, 0, 0.4f),
        new(new Color(224, 140, 98), 0.34f, new Color(168, 122, 62), 0.45f, 0.1f, 0),
    ];

    public static Palette Of(DimensionId id, Biome biome)
    {
        var lean = Leans[(int)biome];
        var night = id.Nearness(Dial.Light, DimensionId.HalfWay);
        var thick = Math.Max(lean.Haze, (id.Nearness(Dial.Air, 9) - 0.25f) / 0.75f);
        var day = On(Days, id, Dial.Light);
        // Whatever hangs in the air is only seen by the light there is.
        var hue = new Color(lean.Sky.ToVector3() * day.ToVector3());
        var low = Color.Lerp(On(SkyLows, id, Dial.Light), hue, lean.OfSky);
        var haze = Color.Lerp(low, day, 0.35f);
        var (grass, rock) = (Color.Lerp(On(Grasses, id, Dial.Grass), lean.Grass, lean.OfGrass), On(Stones, id, Dial.Stone));
        return new Palette(
            Color.Lerp(Color.Lerp(On(SkyTops, id, Dial.Light), hue, lean.OfSky * 0.5f), haze, thick * 0.75f), low, day, haze, thick,
            Math.Clamp((night - 0.5f) / 0.25f, 0, 1),
            grass,
            Color.Lerp(new Color(134, 94, 62), rock, 0.18f + 0.25f * (1 - id.Nearness(Dial.Soil, 2))),
            rock, Color.Lerp(rock, new Color(34, 32, 56), 0.5f),
            Color.Lerp(new Color(52, 116, 180), grass, biome == Biome.Marsh ? 0.5f : 0.22f), lean.Woods);
    }

    /// <summary>What one of the <see cref="Trees"/> has for leaves.</summary>
    public Color LeafOf(int tree) => tree switch
    {
        Trees.Oak => Color.Lerp(Grass, new Color(70, 120, 50), 0.35f),
        Trees.Pine => Color.Lerp(Grass, new Color(24, 66, 56), 0.55f),
        Trees.Bare => new Color(114, 90, 72),
        Trees.Cap => Color.Lerp(new Color(Grass.B, Grass.R, Grass.G), new Color(214, 96, 84), 0.45f),
        Trees.Crystal => Color.Lerp(Grass, new Color(200, 236, 255), 0.65f),
        Trees.Cactus => Cactus,
        _ => Color.Lerp(Grass, new Color(122, 142, 66), 0.5f),
    };

    /// <summary>One green everywhere, since the stem of one is the same as its arms.</summary>
    public static readonly Color Cactus = new(92, 140, 74);

    /// <summary>What ruins are walled with. It was brought from somewhere else, but has been here long enough to take on something of the place.</summary>
    public Color OldStone => Color.Lerp(DeepRock, new Color(158, 164, 184), 0.6f);

    /// <summary>What covers the ground there, or is it, where that isn't grass or earth.</summary>
    public Color ColourOf(Tile loose) => loose switch
    {
        Tile.Sand => Color.Lerp(new Color(228, 206, 148), Rock, 0.18f),
        Tile.Snow => new Color(232, 240, 250),
        Tile.Ash => new Color(92, 84, 90),
        Tile.Clay => Color.Lerp(new Color(186, 98, 62), Rock, 0.14f),
        _ => Earth,
    };

    public static Palette Mix(in Palette a, in Palette b, float t) => new(
        Color.Lerp(a.SkyTop, b.SkyTop, t), Color.Lerp(a.SkyLow, b.SkyLow, t), Color.Lerp(a.Daylight, b.Daylight, t),
        Color.Lerp(a.Haze, b.Haze, t), MathHelper.Lerp(a.HazeDepth, b.HazeDepth, t), MathHelper.Lerp(a.Stars, b.Stars, t),
        Color.Lerp(a.Grass, b.Grass, t), Color.Lerp(a.Earth, b.Earth, t),
        Color.Lerp(a.Rock, b.Rock, t), Color.Lerp(a.DeepRock, b.DeepRock, t), Color.Lerp(a.Water, b.Water, t), MathHelper.Lerp(a.Woods, b.Woods, t));

    private static Color On(Color[] ramp, DimensionId id, Dial dial)
    {
        var at = id[dial] * ramp.Length / (float)DimensionId.Notches;
        return Color.Lerp(ramp[(int)at], ramp[((int)at + 1) % ramp.Length], at - (int)at);
    }

    private static Color[] Ramp(string hex) => [.. hex.Split(' ').Select(h => Convert.ToInt32(h, 16)).Select(v => new Color(v >> 16, v >> 8 & 255, v & 255))];
}
