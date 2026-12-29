using Shadows.Core.Dimensions;
using Shadows.Core.Worlds;

namespace Shadows.Core.Generation;

/// <summary>Makes the land of any dimension, one column at a time, from nothing but its combination.</summary>
public sealed class Land(ulong seed)
{
    /// <summary>Squares round a dimension. Walk this far in a straight line and you are back where you started.</summary>
    public const int Width = 4096;

    /// <summary>The row flat ground sits at.</summary>
    internal const int Datum = 380;

    private const int BedrockRow = Column.Height - 6;
    private const int TreeSpacing = 5;
    /// <summary>Oak, pine, bare, cap and crystal, in the order that the Trees dial comes to them.</summary>
    public const int TreeKinds = 5;

    /// <summary>Half the height of the tightest passage worth making. Someone three squares tall has to fit.</summary>
    private const float NarrowestTunnel = 1.6f;

    /// <summary>Bump this whenever the same combination starts to give different land, so old strongholds can be moved or refused.</summary>
    public const int Version = 2;

    private readonly Lazy<Town> _town = new(() => Generation.Town.Found(new Land(seed)));

    public ulong Seed => seed;

    /// <summary>The one place that was here before any player.</summary>
    public Town Town => _town.Value;

    public Survey Survey(DimensionId id) => new(seed, id);

    /// <summary>Which kind of tree there is most of in a dimension.</summary>
    public static int TreesOf(DimensionId id) => (int)MathF.Round(id[Dial.Trees] * TreeKinds / (float)DimensionId.Notches) % TreeKinds;

    /// <summary>Folds any position onto the ring.</summary>
    public static int Around(int x)
    {
        var m = x % Width;
        return m < 0 ? m + Width : m;
    }

    /// <summary>The short way round the ring from one column to another: negative is west.</summary>
    public static int Between(int from, int to) => Around(to - from + Width / 2) - Width / 2;

    /// <summary>The same for places that aren't whole squares.</summary>
    public static double Between(double from, double to)
    {
        var off = (to - from) % Width;
        return off < -Width / 2.0 ? off + Width : off >= Width / 2.0 ? off - Width : off;
    }

    public Column Raise(Survey s, int x)
    {
        ArgumentNullException.ThrowIfNull(s);
        x = Around(x);
        var column = new Column(s.Id, x);
        var tiles = column.Raw;

        var ground = GroundRow(s, x);
        var reach = (int)MathF.Ceiling(s.OverhangReach) + 1;
        var surface = Shape(s, x, ground, reach, tiles);
        column.Surface = surface;

        var earth = MathF.Max(0, s.EarthDepth * (1 + 0.55f * Flat(s, Layer.Earth, x, 64)));
        var sea = (int)MathF.Round(s.SeaRow);
        var drowned = surface > sea;
        var beach = surface >= sea - 2 && surface <= sea + 9;
        var mouth = drowned ? 0 : Step(0.18f, 0.42f, Flat(s, Layer.Mouth, x, 128));

        for (var row = surface; row < BedrockRow; row++)
        {
            if (tiles[row] == Tile.Air) continue; // The hollow under an overhang.
            var depth = row - surface;
            // Tunnels thin out near the top, except where a cave opens to the sky.
            var loose = MathF.Max(Step(5, 34, depth), mouth * (drowned ? 0 : 1));
            if ((!drowned || depth > 10) && loose > 0.05f && IsCave(s, x, row, depth, loose))
            {
                tiles[row] = Tile.Air;
                continue;
            }
            tiles[row] = depth < earth
                ? beach && depth < 7 ? Tile.Sand : Tile.Dirt
                : Rock(s, x, row, depth);
        }
        for (var row = BedrockRow; row < Column.Height; row++) tiles[row] = Tile.Bedrock;

        Float(s, x, surface, tiles);
        Clothe(tiles, surface, sea);
        for (var row = sea; row < surface; row++) if (tiles[row] == Tile.Air) tiles[row] = Tile.Water;
        Plant(s, x, column, earth);
        return column;
    }

    /// <summary>The row where solid ground would begin if nothing overhung and nothing was hollow.</summary>
    internal float GroundRow(Survey s, int x) =>
        Datum
        - s.RangeHeight * Wildness(s, x) * (0.56f * Heaped(s, Layer.Range, x, 256) + 0.34f * Heaped(s, Layer.Hill, x, 128))
        - s.RiseHeight * Flat(s, Layer.Rise, x, 64)
        - s.RoughHeight * Flat(s, Layer.Rough, x, 16);

    /// <summary>Where the ground of a column really starts, without the work of making the rest of it.</summary>
    internal int SurfaceRow(Survey s, int x)
    {
        var ground = GroundRow(s, x);
        if (s.OverhangReach <= 0) return (int)MathF.Round(ground);
        var (top, reach) = ((int)MathF.Round(ground), (int)MathF.Ceiling(s.OverhangReach) + 1);
        for (var row = top - reach; row <= top + reach; row++) if (IsGround(s, x, row, ground)) return row;
        return top + reach + 1;
    }

    private bool IsGround(Survey s, int x, int row, float ground) => row - ground + s.OverhangReach * Solid(s, Layer.Overhang, x, row, 32, 22) >= 0;

    /// <summary>So one dimension has both its plains and its mountains: 0.3 where it is calm, up to 1.5 where it isn't.</summary>
    private float Wildness(Survey s, int x) => 0.3f + 1.2f * Step(-0.45f, 0.5f, Flat(s, Layer.Region, x, 512));

    /// <summary>Fills in raw rock and returns the first solid row. With enough crags the face leans out over itself.</summary>
    private int Shape(Survey s, int x, float ground, int reach, Span<Tile> tiles)
    {
        var top = (int)MathF.Round(ground);
        if (s.OverhangReach <= 0)
        {
            tiles[top..].Fill(Tile.Stone);
            return top;
        }
        var first = -1;
        for (var row = top - reach; row <= top + reach; row++)
        {
            if (!IsGround(s, x, row, ground)) continue;
            tiles[row] = Tile.Stone;
            if (first < 0) first = row;
        }
        tiles[(top + reach + 1)..].Fill(Tile.Stone);
        return first < 0 ? top + reach + 1 : first;
    }

    private bool IsCave(Survey s, int x, int row, int depth, float loose)
    {
        // Caves gather into systems with solid rock between them, and widen toward the heart of each one.
        var system = Step(s.CaveQuiet, s.CaveQuiet + 0.55f, Solid(s, Layer.System, x, row, 256, 120));
        if (depth > 26 && Solid(s, Layer.Cavern, x, row, 128, 40) > s.CavernSize + 0.25f * (1 - Step(26, 120, depth)) - 0.12f * system) return true;

        var radius = s.TunnelRadius * loose * (0.35f + 0.65f * system);
        if (system <= 0 || radius < NarrowestTunnel) return false;
        // Bends the grid the noise is built on, which would otherwise show as straight runs and crossroads.
        var bend = 0.35f * Noise.At(seed ^ 0xB3ADUL, (float)x / 32, row / 27f, Width / 32);
        return Along(s, Layer.Tunnel, x, row, 64, 38, bend) < radius
            || (depth > 40 && Along(s, Layer.Gallery, x, row, 128, 52, bend) < radius * 0.8f);
    }

    /// <summary>
    /// Squares from here to the middle of the nearest tunnel of a pattern. Tunnels follow a contour line of the noise;
    /// dividing by how steep the noise is gives real distance, so a tunnel is as wide as it says and never a hairline.
    /// </summary>
    private float Along(Survey s, Layer layer, int x, int row, int length, float height, float bend)
    {
        const float contour = 0.1f, farthest = 0.42f, gentlest = 0.016f;
        var (key, z, u, v) = (seed + (ulong)layer * 7919, s.Drift(layer), (float)x / length + bend, row / height + bend);
        var here = Noise.At(key, u, v, z, Width / length) - contour;
        if (MathF.Abs(here) > farthest) return float.MaxValue;
        var across = Noise.At(key, u + 1f / length, v, z, Width / length) - contour - here;
        var down = Noise.At(key, u, v + 1 / height, z, Width / length) - contour - here;
        return MathF.Abs(here) / MathF.Max(gentlest, MathF.Sqrt(across * across + down * down));
    }

    private Tile Rock(Survey s, int x, int row, int depth)
    {
        var bed = depth + 46 * Flat(s, Layer.Deep, x, 64) > 270 ? Tile.Deepstone : Tile.Stone;
        if (depth < 9 || Solid(s, Layer.Vein, x, row, 8, 7) < 0.56f) return bed;
        // Rarer metals lie deeper, and the Ore dial moves the whole ladder.
        var rare = 0.5f * depth / (BedrockRow - Datum) + 0.52f * s.Riches + 0.2f * Solid(s, Layer.Metal, x, row, 64, 60);
        return (int)(rare * 6) switch
        {
            <= 0 => Tile.Coal,
            1 => Tile.Copper,
            2 => Tile.Iron,
            3 => Tile.Silver,
            4 => Tile.Gold,
            _ => Tile.Crystal,
        };
    }

    /// <summary>Islands in the sky, where the air will hold them.</summary>
    private void Float(Survey s, int x, int surface, Span<Tile> tiles)
    {
        if (s.IslandSize >= 0.62f) return;
        const int highest = 150, lowest = 262;
        for (var row = highest; row < Math.Min(lowest, surface - 24); row++)
        {
            // Thinner toward the edges of the band, so islands taper instead of being cut off.
            var edge = Step(0, 26, MathF.Min(row - highest, lowest - row));
            if (Solid(s, Layer.Island, x, row, 64, 20) > s.IslandSize + 0.4f * (1 - edge)) tiles[row] = Tile.Stone;
        }
    }

    /// <summary>Turf on every bit of earth or island that sees the sky, and earth under the turf.</summary>
    private static void Clothe(Span<Tile> tiles, int surface, int sea)
    {
        for (var row = 1; row <= surface; row++)
        {
            if (!tiles[row].IsSolid() || tiles[row - 1].IsSolid()) continue;
            if (row < surface) for (var k = 0; k < 3 && tiles[row + k].IsSolid(); k++) tiles[row + k] = Tile.Dirt;
            if (tiles[row] == Tile.Dirt && row <= sea) tiles[row] = Tile.Turf;
        }
    }

    /// <summary>Each plot keeps its own threshold, so turning Growth adds trees one by one and never reshuffles them.</summary>
    private void Plant(Survey s, int x, Column column, float earth)
    {
        var plot = x / TreeSpacing;
        if (x % TreeSpacing != (int)(Noise.Unit(seed, plot, 501) * (TreeSpacing - 1)) || earth < 1) return;
        if (Noise.Unit(seed, plot, 502) > s.Growth || column[column.Surface] != Tile.Turf) return;
        var kind = (int)s.TreeKind;
        column.TreeKind = (byte)(s.TreeKind - kind > Noise.Unit(seed, plot, 503) ? (kind + 1) % TreeKinds : kind);
        var tall = 4 + (int)(Noise.Unit(seed, plot, 504) * 6);
        for (var row = column.Surface - 1; row >= column.Surface - tall; row--)
        {
            if (column[row] != Tile.Air) break;
            column.Set(row, Tile.Trunk);
        }
    }

    /// <summary>Several ranges of hills on top of each other, as much of each as the dimension has.</summary>
    private float Heaped(Survey s, Layer layer, int x, int length)
    {
        var height = 0f;
        var shares = s.Shares(layer);
        for (var n = 0; n < shares.Length; n++)
            height += shares[n] * Noise.At(seed + (ulong)layer * 7919 + (ulong)n * 104729, (float)x / length, 0.4f, Width / length);
        return height;
    }

    private float Flat(Survey s, Layer layer, int x, int length) =>
        Noise.At(seed + (ulong)layer * 7919, (float)x / length, s.Drift(layer), Width / length);

    private float Solid(Survey s, Layer layer, int x, int row, int length, float height) =>
        Noise.At(seed + (ulong)layer * 7919, (float)x / length, row / height, s.Drift(layer), Width / length);

    private static float Step(float from, float to, float v)
    {
        var t = Math.Clamp((v - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }
}
