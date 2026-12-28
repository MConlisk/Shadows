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
    Count,
}

/// <summary>
/// Everything about a dimension that doesn't depend on where in it you stand, worked out once from its combination.
///
/// This is where a combination becomes a place. The dials are not hashed into a seed, because then one click would
/// give an unrelated world. They are coordinates: every pattern in the land is a cut through a larger pattern, and each
/// click slides the cut a little way along. Neighbours are nearly alike, strangers have nothing in common, and the
/// same combination is the same land for everyone.
/// </summary>
public sealed class Survey
{
    private readonly float[] _drift = new float[(int)Layer.Count];

    internal Survey(ulong seed, DimensionId id)
    {
        Id = id;
        for (var layer = 0; layer < _drift.Length; layer++)
        {
            // Start far apart in noise so no two patterns ever line up.
            var at = 100f * Noise.Unit(seed, layer, -1);
            for (var d = 0; d < DimensionId.Dials; d++)
            {
                var way = Noise.Unit(seed, layer, d);
                var pull = Pace((Layer)layer) * (0.55f + 0.9f * Noise.Unit(seed, layer, d, 1));
                at += (way < 0.5f ? -pull : pull) * id[(Dial)d];
            }
            _drift[layer] = at;
        }

        var hills = id.Share(Dial.Hills);
        var crags = id.Share(Dial.Crags);
        var air = id.Share(Dial.Air);
        RangeHeight = 4 + 104 * hills * (0.4f + 0.6f * hills);
        RiseHeight = 3 + 11 * hills;
        RoughHeight = 0.5f + 5.5f * crags;
        OverhangReach = 15 * Above(crags, 0.25f);
        EarthDepth = 1.5f + 24 * id.Share(Dial.Soil);
        SeaRow = Land.Datum + 62 - 92 * id.Share(Dial.Water);
        TunnelRadius = 2.1f + 3.6f * id.Share(Dial.Caves);
        CaveQuiet = 0.12f - 0.6f * id.Share(Dial.Caves);
        CavernSize = 0.66f - 0.32f * id.Share(Dial.Caves);
        IslandSize = 0.62f - 0.3f * Above(air, 0.55f);
        Growth = 0.04f + 0.8f * id.Share(Dial.Growth);
        TreeKind = id.Share(Dial.Trees);
        Riches = id.Share(Dial.Ore);
    }

    public DimensionId Id { get; }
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
    internal float TreeKind { get; }
    internal float Riches { get; }

    internal float Drift(Layer layer) => _drift[(int)layer];

    /// <summary>
    /// How far one click slides a pattern. What matters is how many squares the ground moves, which is this times the
    /// pattern's height, so the taller a pattern the slower it slides. Too fast, and anyone one click away
    /// would seem to stand in mid-air.
    /// </summary>
    private static float Pace(Layer layer) => layer switch
    {
        Layer.Region or Layer.Range => 0.011f,
        Layer.Hill => 0.016f,
        Layer.Rise => 0.045f,
        Layer.Rough => 0.06f,
        Layer.Overhang or Layer.Earth or Layer.Island => 0.05f,
        _ => 0.045f,
    };

    /// <summary>0 up to <paramref name="start"/>, then a straight climb to 1.</summary>
    private static float Above(float v, float start) => MathF.Max(0, (v - start) / (1 - start));
}
