using Shadows.Core.Dimensions;

namespace Shadows.Core.Generation;

/// <summary>The separate patterns the land is built from. Each one drifts in its own direction as dials turn.</summary>
internal enum Layer
{
    Region,
    Range,
    Hill,
    Rise,
    Rough,
    Overhang,
    Earth,
    Island,
    Tunnel,
    Gallery,
    Cavern,
    System,
    Mouth,
    Vein,
    Metal,
    Deep,
    Dune,
    Pool,
    DeepA,
    DeepB,
    Geode,
    GeodeEdge,
    CrystalVein,
    CrystalSpire,
    SeaCeil,
    SeaFloor,
    SeaIsle,
    DeepCavern,
    DeepTunnel,
    LavaCeil,
    LavaLake,
    Obsidian,
    LavaTunnel,
    LavaTube,
    LavaCrust,
    Count,
}

/// <summary>
/// Everything about a dimension that doesn't depend on where in it you stand, worked out once from its combination.
///
/// This is where a combination becomes a place. The dials are not hashed into a seed, because then one click would
/// give an unrelated world. They are coordinates: every pattern in the land is a cut through a larger pattern, and each
/// click slides the cut a little way along. Neighbours are nearly alike, strangers have nothing in common, and the
/// same combination is the same land for everyone.
///
/// A dial is a circle, so a cut that slides away on one side of it has to come back on the other. Each pattern turns back at
/// a place of its own, and so no two settings of a dial, one on each side, ever give the same land.
///
/// The mountains are too tall for that: slid slowly enough to be safe for whoever is one click away, they would hardly have
/// moved half way round. So they are several ranges on top of each other, and a dial goes round between having one of them
/// and having its opposite, valleys for peaks. Two dimensions are as alike as their dials are near, and where the darkness
/// lives, most of the town's hills are valleys.
/// </summary>
public sealed class Survey
{
    /// <summary>How many ranges there are, one on top of another.</summary>
    internal const int Ranges = 6;

    /// <summary>The cosine of every notch round a circle. Written out, since processors don't all work out the same one.</summary>
    private static readonly float[] Round =
        [1, 0.9238795f, 0.70710677f, 0.38268343f, 0, -0.38268343f, -0.70710677f, -0.9238795f, -1, -0.9238795f, -0.70710677f, -0.38268343f, 0, 0.38268343f, 0.70710677f, 0.9238795f];

    private readonly float[] _drift = new float[(int)Layer.Count];
    private readonly float[] _shares = new float[2 * Ranges];

    internal Survey(ulong seed, DimensionId id)
    {
        Id = id;
        Climate = new Climate(seed, id, x => Land.Region(seed, this, x));
        for (var layer = 0; layer < _drift.Length; layer++)
        {
            // Start far apart in noise so no two patterns ever line up.
            var at = 100f * Noise.Unit(seed, layer, -1);
            for (var d = 0; d < DimensionId.Dials; d++)
            {
                var pull = Pace((Layer)layer) * (0.55f + 0.9f * Noise.Unit(seed, layer, d, 1));
                var apart = MathF.Abs(id[(Dial)d] - DimensionId.Notches * Noise.Unit(seed, layer, d));
                at += pull * MathF.Min(apart, DimensionId.Notches - apart);
            }
            _drift[layer] = at;
        }

        for (var n = 0; n < _shares.Length; n++)
        {
            _shares[n] = Noise.Unit(seed, n, -2) < 0.5f ? -Constant : Constant;
            for (var d = 0; d < DimensionId.Dials; d++)
                _shares[n] += Even * Round[(id[(Dial)d] + (int)(DimensionId.Notches * Noise.Unit(seed, n, d, 2))) & (DimensionId.Notches - 1)];
        }

        // Which notch each of these is most at is different in every world. The town is at 0 and the darkness at 8, and none
        // is at either, so nothing is exactly the same on both ways round between them.
        float Near(Dial dial, int from, int to)
        {
            var notch = from + (int)((to - from + 1) * Noise.Unit(seed, (int)dial, -3));
            return id.Nearness(dial, Noise.Unit(seed, (int)dial, -4) < 0.5f ? notch : DimensionId.Notches - notch);
        }
        var hills = Near(Dial.Hills, 5, 7);
        var crags = Near(Dial.Crags, 6, 7);
        var caves = Near(Dial.Caves, 3, 6);
        RangeHeight = 13 + 63 * hills;
        RiseHeight = 3 + 11 * hills;
        RoughHeight = 0.5f + 5.5f * crags;
        OverhangReach = 15 * Above(crags, 0.25f);
        EarthDepth = 1.5f + 24 * Near(Dial.Soil, 2, 5);
        SeaRow = Land.Datum + 60 - 68 * Near(Dial.Water, 4, 6);
        TunnelRadius = 2.1f + 3.6f * caves;
        CaveQuiet = 0.12f - 0.6f * caves;
        CavernSize = 0.66f - 0.32f * caves;
        IslandSize = 0.62f - 0.3f * Above(Near(Dial.Air, 4, 6), 0.5f);
        Growth = 0.04f + 0.8f * Near(Dial.Growth, 3, 6);
        TreeKind = id[Dial.Trees] * Trees.Common / (float)DimensionId.Notches;
        Riches = 0.15f + 0.85f * id.Nearness(Dial.Ore, DimensionId.HalfWay);
    }

    /// <summary>
    /// How much of each range there is whatever the dials say, and how much each dial has a say in. With more of the second,
    /// strangers have less in common, but a click moves the ground further. Together they make all the ranges as tall as one
    /// would be.
    /// </summary>
    private const float Constant = 0.27f, Even = 0.125f;

    public DimensionId Id { get; }
    /// <summary>Which kinds of country there are here.</summary>
    internal Climate Climate { get; }
    public IEnumerable<Biome> Biomes => Climate.Has;
    internal float RangeHeight { get; }
    internal float RiseHeight { get; }
    internal float RoughHeight { get; }
    internal float OverhangReach { get; }
    internal float EarthDepth { get; }
    internal float SeaRow { get; }
    internal float TunnelRadius { get; }
    internal float CaveQuiet { get; }
    internal float CavernSize { get; }
    internal float IslandSize { get; }
    internal float Growth { get; }
    /// <summary>Which kind of tree grows here, and in between two, how much there is of the next.</summary>
    internal float TreeKind { get; }
    internal float Riches { get; }

    internal float Drift(Layer layer) => _drift[(int)layer];

    /// <summary>How much there is of each range, less than none if it is upside down. The mountains and the hills on them have their own.</summary>
    internal ReadOnlySpan<float> Shares(Layer layer) => _shares.AsSpan(layer == Layer.Range ? 0 : Ranges, Ranges);

    /// <summary>
    /// How far one click slides a pattern. What matters is how many squares the ground moves, which is this times the
    /// pattern's height, so the taller a pattern the slower it slides. Too fast, and anyone one click away
    /// would seem to stand in mid-air.
    /// </summary>
    private static float Pace(Layer layer) => layer switch
    {
        Layer.Region => 0.011f,
        Layer.Rise => 0.045f,
        Layer.Rough => 0.06f,
        Layer.Overhang or Layer.Earth or Layer.Island or Layer.Pool => 0.05f,
        Layer.Dune => 0.03f,
        _ => 0.045f,
    };

    /// <summary>0 up to <paramref name="start"/>, then a straight climb to 1.</summary>
    private static float Above(float v, float start) => MathF.Max(0, (v - start) / (1 - start));
}
