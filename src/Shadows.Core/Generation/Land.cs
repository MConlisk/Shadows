using Shadows.Core.Dimensions;
using Shadows.Core.Worlds;

namespace Shadows.Core.Generation;

/// <summary>
/// Makes the land of any dimension of one world, a column at a time, from nothing but the world's seed and the dimension's
/// combination. Another seed is another world: another town, other country, and nothing where it was.
/// </summary>
public sealed class Land(ulong seed)
{
    /// <summary>Squares round a dimension. Walk this far in a straight line and you are back where you started.</summary>
    public const int Width = 4096;

    /// <summary>The row flat ground sits at.</summary>
    internal const int Datum = 380;

    private const int BedrockRow = Column.Height - 6;
    /// <summary>Depth over which the old country's metals ran from common to rare. The folds below go on as rich, and no further.</summary>
    private const int OreDepth = 638;
    /// <summary>Where the lake of fire in the bottom fold usually lies, and how much it rises and falls.</summary>
    private const int LavaAt = 2770, LavaRise = 40;
    /// <summary>How far the land in a column of a fold has to rise before it is a kind of country of its own.</summary>
    private const float IslandAt = 0.18f;
    /// <summary>Columns across one stretch of a fold's kind of country. It divides the ring, so it joins up with itself.</summary>
    private const int DeepWide = 256;
    private const int TreeSpacing = 5;
    /// <summary>Half the height of the tightest passage worth making. Someone three squares tall has to fit.</summary>
    private const float NarrowestTunnel = 1.6f;

    /// <summary>Bump this whenever the same combination starts to give different land, so old strongholds can be moved or refused.</summary>
    public const int Version = 5;

    private readonly Lazy<Town> _town = new(() => Generation.Town.Found(new Land(seed)));

    public ulong Seed => seed;

    /// <summary>Nobody ever built anything in it but the town. For looking at the land by itself.</summary>
    internal bool IsWild { get; init; }

    /// <summary>The one place that was here before any player.</summary>
    public Town Town => _town.Value;

    public Survey Survey(DimensionId id) => new(seed, id);

    /// <summary>The kind of tree that grows in a dimension wherever its country has none of its own.</summary>
    public static int TreesOf(DimensionId id) => (int)MathF.Round(id[Dial.Trees] * Trees.Common / (float)DimensionId.Notches) % Trees.Common;

    /// <summary>What kind of country a column is part of, without the work of making it.</summary>
    public static Ground GroundAt(Survey s, int x)
    {
        ArgumentNullException.ThrowIfNull(s);
        return s.Climate.GroundAt(Around(x));
    }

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

        var lie = Lie.Of(s, x);
        var ground = GroundRow(s, x, lie);
        var sea = (int)MathF.Round(s.SeaRow);
        var surface = Shape(s, x, ground, lie, tiles);
        var pool = Pool(s, x, ground, lie);
        tiles.Slice(surface, pool).Fill(Tile.Water);
        surface += pool;
        (column.Surface, column.Ground) = (surface, lie.Ground);
        (column.Deep0, column.Deep1) = (DeepAt(s, 0, x), DeepAt(s, 1, x));

        var earth = MathF.Max(0, s.EarthDepth * lie.Earth * (1 + 0.55f * Flat(s, Layer.Earth, x, 64)));
        var drowned = surface > sea || pool > 0;
        var beach = surface >= sea - 2 && surface <= sea + 9;
        // No cave opens beside a pool, or its water would have nothing to hold it.
        var mouth = drowned || lie.Pools > 0.3f ? 0 : Step(0.18f, 0.42f, Flat(s, Layer.Mouth, x, 128));

        for (var row = surface; row < Folds.Height; row++)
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
                ? beach && depth < 7 ? Tile.Sand : CountryAt(s, x, row, lie.Ground).Earthy
                : Rock(s, x, row, depth, lie.Riches);
        }
        // The first fold's own kind of country starts further down, and the two folds below it are wholly under the ground.
        FirstFold(s, x, tiles, surface, lie, column.Deep0);
        SecondFold(s, x, tiles, surface, lie, column.Deep1);
        BottomFold(s, x, tiles);
        for (var row = BedrockRow; row < Column.Height; row++) tiles[row] = Tile.Bedrock;

        Float(s, x, surface - pool, tiles);
        // The tops of the mountains are white whatever is growing at the foot of them.
        var isPeak = lie.Ground.Biome == Biome.Highlands && surface < SnowRow + 12 * Flat(s, Layer.Earth, x, 16);
        var country = CountryAt(s, x, surface, lie.Ground);
        Clothe(tiles, surface, pool > 0 ? 0 : sea, isPeak ? Tile.Snow : country.Cover, country.Earthy);
        for (var row = sea; row < surface; row++) if (tiles[row] == Tile.Air) tiles[row] = Tile.Water;
        if (!isPeak) Plant(s, x, column, earth, lie.Growth, country);
        return column;
    }

    /// <summary>Which of the two kinds of country in a column has a square of it. Where they meet there are patches of each in the other.</summary>
    private Country CountryAt(Survey s, int x, int row, Ground ground) =>
        Country.Of(ground.Share > 0 && Solid(s, Layer.Earth, x, row, 16, 9) > 1 - 2 * ground.Share ? ground.Beside : ground.Biome);

    /// <summary>Above this row a mountain has snow on it.</summary>
    private const int SnowRow = Datum - 58;

    /// <summary>
    /// How the ground lies in one column: what every kind of country there is some of makes of it, each as much as there is
    /// of it. So one kind runs into the next with no seam.
    /// </summary>
    internal readonly record struct Lie(Ground Ground, float Relief, float Lift, float Rough, float Lean, float Growth, float Earth, float Waves, float Steps, float Pools, float Riches)
    {
        public static Lie Of(Survey s, int x)
        {
            Span<(Biome Biome, float Share)> shares = stackalloc (Biome, float)[Climate.Most];
            shares = shares[..s.Climate.Mix(x, shares)];
            var lie = new Lie(Climate.Foremost(shares), 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
            foreach (var (biome, share) in shares)
            {
                var c = Country.Of(biome);
                lie = new Lie(lie.Ground, lie.Relief + share * c.Relief, lie.Lift + share * c.Lift, lie.Rough + share * c.Rough, lie.Lean + share * c.Lean, lie.Growth + share * c.Growth,
                    lie.Earth + share * c.Earth, lie.Waves + share * c.Waves, lie.Steps + share * c.Steps, lie.Pools + share * c.Pools, lie.Riches + share * c.Riches);
            }
            return lie;
        }
    }

    /// <summary>The row where solid ground would begin if nothing overhung and nothing was hollow.</summary>
    internal float GroundRow(Survey s, int x) => GroundRow(s, x, Lie.Of(s, x));

    private float GroundRow(Survey s, int x, in Lie lie)
    {
        var up = lie.Lift
            + s.RangeHeight * lie.Relief * Wildness(s, x) * (0.56f * Heaped(s, Layer.Range, x, 256) + 0.34f * Heaped(s, Layer.Hill, x, 128))
            + s.RiseHeight * MathF.Min(1, 0.3f + 0.7f * lie.Relief) * Flat(s, Layer.Rise, x, 64)
            + s.RoughHeight * lie.Rough * Flat(s, Layer.Rough, x, 16);
        if (lie.Waves > 0) up += lie.Waves * (0.5f + Flat(s, Layer.Dune, x, 32));
        if (lie.Steps > 0)
        {
            const float step = 13;
            var whole = MathF.Floor(up / step);
            up += lie.Steps * (step * (whole + Step(0.2f, 0.8f, up / step - whole)) - up);
        }
        return Datum - up;
    }

    /// <summary>Where the ground of a column really starts, without the work of making the rest of it.</summary>
    internal int SurfaceRow(Survey s, int x)
    {
        var lie = Lie.Of(s, x);
        var ground = GroundRow(s, x, lie);
        var top = (int)MathF.Round(ground);
        var lean = s.OverhangReach * lie.Lean;
        if (lean <= 0) return top + Pool(s, x, ground, lie);
        var reach = (int)MathF.Ceiling(lean) + 1;
        for (var row = top - reach; row <= top + reach; row++) if (IsGround(s, x, row, ground, lean)) return row;
        return top + reach + 1;
    }

    /// <summary>How deep a pool there is in level ground, where there is one. Its water is as high as the ground beside it.</summary>
    private int Pool(Survey s, int x, float ground, in Lie lie)
    {
        if (lie.Pools < 0.4f || s.OverhangReach * lie.Lean > 0) return 0;
        var deep = (int)(lie.Pools * 11 * (Flat(s, Layer.Pool, x, 32) - 0.02f));
        if (deep <= 0) return 0;
        var top = MathF.Round(ground);
        return top <= s.SeaRow && IsLevel(Around(x - 1)) && IsLevel(Around(x + 1)) ? Math.Min(deep, 5) : 0;

        // Ground that leans out over itself isn't where it would otherwise be.
        bool IsLevel(int beside) => Lie.Of(s, beside) is var next && s.OverhangReach * next.Lean <= 0 && MathF.Round(GroundRow(s, beside, next)) == top;
    }

    private bool IsGround(Survey s, int x, int row, float ground, float lean) => row - ground + lean * Solid(s, Layer.Overhang, x, row, 32, 22) >= 0;

    /// <summary>So one dimension has both its plains and its mountains: 0.3 where it is calm, up to 1.4 where it isn't.</summary>
    private float Wildness(Survey s, int x) => 0.3f + 1.1f * Step(-0.45f, 0.5f, Region(seed, s, x));

    /// <summary>Where the calm and the wild parts of a dimension are.</summary>
    internal static float Region(ulong seed, Survey s, int x) => Noise.At(seed + (ulong)Layer.Region * 7919, (float)x / 512, s.Drift(Layer.Region), Width / 512);

    /// <summary>Fills in raw rock and returns the first solid row. With enough crags the face leans out over itself.</summary>
    private int Shape(Survey s, int x, float ground, in Lie lie, Span<Tile> tiles)
    {
        var top = (int)MathF.Round(ground);
        var lean = s.OverhangReach * lie.Lean;
        if (lean <= 0)
        {
            tiles[top..].Fill(Tile.Stone);
            return top;
        }
        var (first, reach) = (-1, (int)MathF.Ceiling(lean) + 1);
        for (var row = top - reach; row <= top + reach; row++)
        {
            if (!IsGround(s, x, row, ground, lean)) continue;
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

    private static readonly DeepBiome[] FirstKinds = [DeepBiome.CrystalCaves, DeepBiome.GiantGeode, DeepBiome.DeepOcean];
    private static readonly DeepBiome[] SecondKinds = [DeepBiome.GiantCrystalCaverns, DeepBiome.FloodedCaverns, DeepBiome.DryCaverns];

    /// <summary>Which kind of under-country a fold has in a column. The bottom fold is all one kind.</summary>
    internal DeepBiome DeepAt(Survey s, int fold, int x)
    {
        if (fold == 2) return DeepBiome.LavaTunnels;
        var (layer, kinds) = fold == 0 ? (Layer.DeepA, FirstKinds) : (Layer.DeepB, SecondKinds);
        var at = 0.5f + 0.5f * Flat(s, layer, x, DeepWide);
        return kinds[Math.Clamp((int)(at * kinds.Length), 0, kinds.Length - 1)];
    }

    private float IslandOf(Survey s, int x) => Flat(s, Layer.Obsidian, x, 512);

    /// <summary>The row the lava comes up to in the bottom fold at a column.</summary>
    internal int LavaRow(Survey s, int x) => LavaAt + (int)MathF.Round(LavaRise * Flat(s, Layer.LavaLake, x, 512));

    /// <summary>The first row of an island of obsidian in the bottom fold, or null where there is only lava.</summary>
    internal int? IslandTop(Survey s, int x)
    {
        var isle = IslandOf(s, x);
        if (isle <= IslandAt) return null;
        return LavaRow(s, x) - (20 + (int)(150 * Step(IslandAt, 0.55f, isle)));
    }

    /// <summary>The first fold below the shallow earth: crystal caves, geodes, or a sea under a roof of rock.</summary>
    private void FirstFold(Survey s, int x, Span<Tile> tiles, int surface, in Lie lie, DeepBiome biome)
    {
        var from = Math.Max(Folds.DeepFrom, surface + 1);
        if (from >= Folds.Height) return;
        // A seam of solid rock between two kinds, so no cave or sea runs out of one into the other.
        if (biome != DeepAt(s, 0, x - 1) || biome != DeepAt(s, 0, x + 1))
        {
            for (var row = from; row < Folds.Height; row++) tiles[row] = Rock(s, x, row, row - surface, lie.Riches);
            return;
        }
        switch (biome)
        {
            case DeepBiome.CrystalCaves:
                for (var row = from; row < Folds.Height; row++)
                {
                    if (!tiles[row].IsSolid()) continue;
                    var isEdge = (row > 0 && !tiles[row - 1].IsSolid()) || (row + 1 < Folds.Height && !tiles[row + 1].IsSolid());
                    if (Solid(s, Layer.CrystalVein, x, row, isEdge ? 16 : 64, isEdge ? 8 : 48) > (isEdge ? 0.5f : 0.7f)) tiles[row] = Tile.Crystal;
                }
                break;
            case DeepBiome.GiantGeode:
                for (var row = from; row < Folds.Height; row++)
                {
                    var g = Solid(s, Layer.Geode, x, row, 128, 96);
                    if (g > 0.42f) tiles[row] = Tile.Air;
                    else if (g > 0.34f || tiles[row].IsSolid() && Solid(s, Layer.GeodeEdge, x, row, 32, 24) > 0.66f) tiles[row] = Tile.Crystal;
                }
                break;
            default:
                Ocean(s, x, tiles, surface, from);
                break;
        }
    }

    /// <summary>A sea held up by a roof of rock, with a sandy floor and stacks of deepstone standing in it.</summary>
    private void Ocean(Survey s, int x, Span<Tile> tiles, int surface, int from)
    {
        const int ceil = 610, floor = 900;
        var top = Math.Max(surface + 18, ceil + (int)MathF.Round(35 * Flat(s, Layer.SeaCeil, x, 256)));
        var bed = Math.Max(top + 40, floor + (int)MathF.Round(15 * Flat(s, Layer.SeaFloor, x, 128)));
        var rise = (int)MathF.Round(170 * Step(0.08f, 0.5f, Flat(s, Layer.SeaIsle, x, 64)));
        for (var row = from; row < Folds.Height; row++)
        {
            if (row < top) continue;
            if (row < bed) tiles[row] = rise > 0 && row >= bed - rise ? Tile.Deepstone : Tile.Water;
            else if (row < bed + 4 && row < Folds.Height) tiles[row] = Tile.Sand;
            else tiles[row] = Tile.Deepstone;
        }
    }

    /// <summary>The second fold: great caverns, some of them flooded and some of them full of crystal.</summary>
    private void SecondFold(Survey s, int x, Span<Tile> tiles, int surface, in Lie lie, DeepBiome biome)
    {
        const int top = Folds.Height, bottom = Folds.Bottom, flood = 1500;
        if (biome != DeepAt(s, 1, x - 1) || biome != DeepAt(s, 1, x + 1))
        {
            for (var row = top; row < bottom; row++) tiles[row] = Rock(s, x, row, row - surface, lie.Riches);
            return;
        }
        var bend = 0.35f * Noise.At(seed ^ 0xB3ADUL, (float)x / 32, s.Drift(Layer.DeepTunnel), Width / 32);
        var (open, radius) = biome switch
        {
            DeepBiome.GiantCrystalCaverns => (0.2f, 4.4f),
            DeepBiome.FloodedCaverns => (0.3f, 2.6f),
            _ => (0.3f, 2.8f),
        };
        for (var row = top; row < bottom; row++)
        {
            var cavern = Solid(s, Layer.DeepCavern, x, row, 256, 140);
            var isCave = cavern > open || Along(s, Layer.DeepTunnel, x, row, 128, 56, bend) < radius * (0.4f + 0.6f * Step(-0.2f, 0.4f, cavern));
            if (isCave)
            {
                if (biome == DeepBiome.FloodedCaverns && row >= flood) tiles[row] = Tile.Water;
                else if (biome == DeepBiome.GiantCrystalCaverns && Solid(s, Layer.CrystalSpire, x, row, 32, 32) > 0.58f) tiles[row] = Tile.Crystal;
                else tiles[row] = Tile.Air;
                continue;
            }
            tiles[row] = Rock(s, x, row, row - surface, lie.Riches);
            if (biome == DeepBiome.GiantCrystalCaverns && row > top && tiles[row - 1] == Tile.Air && Solid(s, Layer.CrystalVein, x, row, 16, 14) > 0.5f) tiles[row] = Tile.Crystal;
        }
    }

    /// <summary>The bottom fold: a roof of rock laced with tunnels of air and of fire, and under it a deep lake of lava with islands of obsidian standing in it.</summary>
    private void BottomFold(Survey s, int x, Span<Tile> tiles)
    {
        const int top = Folds.Bottom, bottom = BedrockRow;
        var ceiling = 2230 + (int)MathF.Round(70 * Flat(s, Layer.LavaCeil, x, 256));
        var lava = LavaRow(s, x);
        var island = IslandTop(s, x);
        var bend = 0.35f * Noise.At(seed ^ 0x1A7AUL, (float)x / 32, 0.5f * s.Drift(Layer.LavaTunnel), Width / 32);
        for (var row = top; row < bottom; row++)
        {
            if (row <= ceiling)
            {
                if (Along(s, Layer.LavaTunnel, x, row, 128, 56, bend) < 2.8f) tiles[row] = Tile.Air;
                else if (Along(s, Layer.LavaTube, x, row, 128, 56, bend + 0.37f) < 1.7f) tiles[row] = Tile.Lava;
                else tiles[row] = row > ceiling - 6 && Solid(s, Layer.LavaCrust, x, row, 32, 10) > 0.2f ? Tile.Obsidian : Tile.Deepstone;
            }
            else if (island is { } it && row >= it)
                tiles[row] = row <= it + 4 || Solid(s, Layer.Obsidian, x, row, 32, 16) > -0.15f ? Tile.Obsidian : Tile.Deepstone;
            else if (row >= lava) tiles[row] = Tile.Lava;
            else tiles[row] = Tile.Air;
        }
    }

    private Tile Rock(Survey s, int x, int row, int depth, float riches)
    {
        var bed = depth + 46 * Flat(s, Layer.Deep, x, 64) > 270 ? Tile.Deepstone : Tile.Stone;
        if (depth < 9 || Solid(s, Layer.Vein, x, row, 8, 7) < 0.56f) return bed;
        // Rarer metals lie deeper, and the Ore dial moves the whole ladder. Below the old bedrock they stay as rare as they got.
        var rare = 0.5f * MathF.Min(1, depth / (float)OreDepth) + 0.52f * s.Riches + riches + 0.2f * Solid(s, Layer.Metal, x, row, 64, 60);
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

    /// <summary>Turf, or whatever there is in place of it, on every bit of earth or island that sees the sky, and earth under that.</summary>
    private static void Clothe(Span<Tile> tiles, int surface, int sea, Tile cover, Tile earthy)
    {
        for (var row = 1; row <= surface; row++)
        {
            if (!tiles[row].IsSolid() || tiles[row - 1].IsSolid()) continue;
            if (row < surface) for (var k = 0; k < 3 && tiles[row + k].IsSolid(); k++) tiles[row + k] = earthy;
            if (tiles[row] == earthy && row <= sea) tiles[row] = cover;
        }
    }

    /// <summary>Each plot keeps its own threshold, so turning Growth adds trees one by one and never reshuffles them.</summary>
    private void Plant(Survey s, int x, Column column, float earth, float growth, Country country)
    {
        var plot = x / TreeSpacing;
        if (x % TreeSpacing != (int)(Noise.Unit(seed, plot, 501) * (TreeSpacing - 1)) || earth < 1) return;
        if (Noise.Unit(seed, plot, 502) > growth * (0.2f + s.Growth) || column[column.Surface] != country.Cover) return;
        var kind = (int)s.TreeKind;
        column.TreeKind = (byte)(country.Tree ?? (s.TreeKind - kind > Noise.Unit(seed, plot, 503) ? (kind + 1) % Trees.Common : kind));
        var tall = column.TreeKind == Trees.Cactus ? 3 + (int)(Noise.Unit(seed, plot, 504) * 3) : 4 + (int)(Noise.Unit(seed, plot, 504) * 6);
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
