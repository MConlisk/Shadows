using Shadows.Core.Dimensions;
using Shadows.Core.Worlds;

namespace Shadows.Core.Generation;

/// <summary>A kind of country. A dimension has several, side by side, and none has them all.</summary>
public enum Biome : byte
{
    /// <summary>Open grass and few trees. There is always some of it where the town is.</summary>
    Meadow,
    /// <summary>Trees, close together.</summary>
    Woods,
    /// <summary>Sand in long waves, and cactus.</summary>
    Dunes,
    /// <summary>Flat, low and full of pools.</summary>
    Marsh,
    /// <summary>The tallest mountains there are, with snow on them.</summary>
    Highlands,
    /// <summary>Snow on everything.</summary>
    Frost,
    /// <summary>Fungus as tall as trees.</summary>
    Glowcaps,
    /// <summary>Burnt land. There is always some of it where the darkness lives.</summary>
    Ashes,
    /// <summary>Crystal grows here as trees do elsewhere.</summary>
    Shards,
    /// <summary>Red clay in steps, and rich in metal.</summary>
    Badlands,
}

/// <summary>What is always true of a kind of country, next to the dimension it is in.</summary>
/// <param name="Relief">How tall its hills are.</param>
/// <param name="Lift">Squares it stands higher than the land round it.</param>
/// <param name="Rough">How broken the ground is.</param>
/// <param name="Lean">How far cliffs lean out over themselves.</param>
/// <param name="Growth">How close together its trees are.</param>
/// <param name="Earth">How deep the earth is.</param>
/// <param name="Waves">Height of its dunes, in squares.</param>
/// <param name="Steps">How much of its height goes up in steps.</param>
/// <param name="Pools">How much of it is under water.</param>
/// <param name="Riches">How much further up the ladder of metals it is.</param>
/// <param name="Cover">What is on top of the earth.</param>
/// <param name="Earthy">What there is in place of earth.</param>
/// <param name="Tree">The kind of tree that grows here, or null for whatever kind the dimension has.</param>
public sealed record Country(float Relief, float Lift, float Rough, float Lean, float Growth, float Earth, float Waves, float Steps, float Pools, float Riches, Tile Cover, Tile Earthy, int? Tree)
{
    public static Country Of(Biome biome) => All[(int)biome];

    private static readonly Country[] All =
    [
        new(0.85f, 0, 0.6f, 0.3f, 0.18f, 1.1f, 0, 0, 0, 0, Tile.Turf, Tile.Dirt, null),
        new(1, 0, 0.8f, 0.8f, 1.25f, 1.2f, 0, 0, 0, 0, Tile.Turf, Tile.Dirt, null),
        new(0.8f, 0, 0.2f, 0, 0.12f, 1.3f, 8, 0, 0, 0.02f, Tile.Sand, Tile.Sand, Trees.Cactus),
        new(0.5f, -3, 0.2f, 0, 0.5f, 1.4f, 0, 0, 1, 0, Tile.Turf, Tile.Dirt, Trees.Willow),
        new(1.15f, 3, 1.4f, 1.2f, 0.3f, 0.4f, 0, 0, 0, 0.05f, Tile.Turf, Tile.Dirt, null),
        new(1, 2, 0.8f, 0.8f, 0.55f, 0.9f, 0, 0, 0, 0.02f, Tile.Snow, Tile.Dirt, Trees.Pine),
        new(0.9f, 0, 0.9f, 1, 0.85f, 1.2f, 0, 0, 0, 0.03f, Tile.Turf, Tile.Dirt, Trees.Cap),
        new(1, 1, 1.3f, 1, 0.4f, 0.8f, 0, 0, 0, 0.05f, Tile.Ash, Tile.Dirt, Trees.Bare),
        new(1.1f, 2, 1.3f, 1.2f, 0.6f, 0.5f, 0, 0, 0, 0.12f, Tile.Turf, Tile.Dirt, Trees.Crystal),
        new(1, 3, 0.5f, 0.7f, 0.1f, 1.2f, 0, 0.7f, 0, 0.1f, Tile.Clay, Tile.Clay, Trees.Bare),
    ];
}

/// <summary>Every kind of tree.</summary>
public static class Trees
{
    public const int Oak = 0, Pine = 1, Bare = 2, Cap = 3, Crystal = 4, Cactus = 5, Willow = 6;
    /// <summary>The first so many come round as a dimension's own. The others grow only in their own kind of country.</summary>
    public const int Common = 5;
    public const int Kinds = 7;
}

/// <summary>What one column is made of: one kind of country, and near where it gives way to another, some of that.</summary>
/// <param name="Beside">The next kind of country, or the same one if there is no other near.</param>
/// <param name="Share">How much of it there is of the other: 0, up to a half where they meet.</param>
public readonly record struct Ground(Biome Biome, Biome Beside, float Share)
{
    public static Ground Only(Biome biome) => new(biome, biome, 0);
}

/// <summary>
/// Which kinds of country a dimension has, and where in it they lie.
///
/// Every kind has an opposite, and which is whose is different in every world. A dimension has one of each two, and the
/// nearer it is to where that one is most at home the more of it there is. In between, one has shrunk to nothing before
/// the other begins. So a dimension has several kinds and never all of them, and one click makes hardly any difference.
///
/// Where a kind lies has nothing to do with the dimension: wherever there is a wood, it is somewhere in the same stretch of
/// the world. Mountains and marshes lie where the ground is tall and where it is flat, in any dimension.
/// </summary>
internal sealed class Climate
{
    /// <summary>How far past the middle between two opposites a dimension must be for there to be as much of one as there can be.</summary>
    private const float Settled = 0.32f;
    /// <summary>Right at the middle there is a little of both.</summary>
    private const float Overlap = 0.01f;
    /// <summary>How near two kinds must come to each other to be mixed.</summary>
    private const float Mingling = 0.35f;
    private const int Longest = 512, Long = 128;
    /// <summary>As many settings as there are for each two opposites, apart from the first two.</summary>
    private const int Each = DimensionId.Dials / 4;

    private static readonly Biome[] Some = [Biome.Woods, Biome.Dunes, Biome.Marsh, Biome.Highlands], Others = [Biome.Frost, Biome.Glowcaps, Biome.Shards, Biome.Badlands];

    /// <summary>As many kinds as there can ever be some of in one place.</summary>
    public const int Most = 10;

    private readonly ulong _seed;
    private readonly Func<int, float> _region;
    private readonly (Biome Biome, float Weight)[] _has;

    /// <param name="region">How tall the hills are at a column, from -1 to 1.</param>
    public Climate(ulong seed, DimensionId id, Func<int, float> region)
    {
        (_seed, _region) = (seed, region);
        // The town is in green country, and the darkness in burnt.
        var has = new List<(Biome Biome, float Weight)>();
        Add(Biome.Meadow, Biome.Ashes, 1 - id.ClicksTo(DimensionId.Top) / (float)DimensionId.Furthest);
        var others = Shuffled(Others.Length, 13);
        // Every setting decides between the same two opposites wherever it is turned.
        var dials = Shuffled(DimensionId.Dials, 12);
        for (var n = 0; n < Some.Length; n++)
        {
            var near = 0f;
            for (var k = 0; k < Each; k++)
            {
                var dial = dials[n * Each + k];
                near += id.Nearness((Dial)dial, (int)(DimensionId.Notches * Noise.Unit(seed, dial, 11)));
            }
            Add(Some[n], Others[others[n]], near / Each);
        }
        _has = [.. has.OrderByDescending(h => h.Weight).ThenBy(h => h.Biome)];

        void Add(Biome one, Biome other, float near)
        {
            if (near > 0.5f - Overlap) has.Add((one, MathF.Sqrt(MathF.Min(1, (near - 0.5f + Overlap) / Settled))));
            if (near < 0.5f + Overlap) has.Add((other, MathF.Sqrt(MathF.Min(1, (0.5f - near + Overlap) / Settled))));
        }

        int[] Shuffled(int count, int which) => [.. Enumerable.Range(0, count).OrderBy(n => Noise.Hash(seed, n, which))];
    }

    /// <summary>What it has, the commonest first.</summary>
    public IEnumerable<Biome> Has => _has.Select(h => h.Biome);

    /// <summary>What a column is made of. There may be some of every kind of country in it, and they add up to 1.</summary>
    /// <param name="shares">Room for <see cref="Most"/> of them.</param>
    /// <returns>How many there are.</returns>
    public int Mix(int x, Span<(Biome Biome, float Share)> shares)
    {
        Span<float> strength = stackalloc float[Most];
        var (best, region) = (0f, _region(x));
        for (var n = 0; n < _has.Length; n++)
        {
            var key = _seed + 0xB10E5UL + (ulong)_has[n].Biome * 15485863;
            var lie = _has[n].Biome switch
            {
                Biome.Highlands => 1.3f * region,
                Biome.Marsh => -1.3f * region,
                _ => 1.1f * Noise.At(key, (float)x / Longest, 0.3f, Land.Width / Longest),
            } + 0.45f * Noise.At(key, (float)x / Long, 7.3f, Land.Width / Long);
            // Never less than nothing, so that one with no weight to it can't come out on top anywhere.
            strength[n] = _has[n].Weight * MathF.Max(0.05f, 0.55f + lie);
            best = MathF.Max(best, strength[n]);
        }
        var (count, all) = (0, 0f);
        for (var n = 0; n < _has.Length; n++)
        {
            var near = 1 - (best - strength[n]) / (Mingling * best);
            if (near <= 0) continue;
            shares[count++] = (_has[n].Biome, near * near);
            all += near * near;
        }
        for (var n = 0; n < count; n++) shares[n].Share /= all;
        return count;
    }

    /// <summary>The two there are most of in a column.</summary>
    public Ground GroundAt(int x)
    {
        Span<(Biome Biome, float Share)> shares = stackalloc (Biome, float)[Most];
        return Foremost(shares[..Mix(x, shares)]);
    }

    internal static Ground Foremost(ReadOnlySpan<(Biome Biome, float Share)> shares)
    {
        var (first, second) = (shares[0], (shares[0].Biome, Share: 0f));
        foreach (var share in shares[1..])
            if (share.Share > first.Share) (first, second) = (share, first);
            else if (share.Share > second.Share) second = share;
        return new(first.Biome, second.Biome, second.Share / (first.Share + second.Share));
    }
}
