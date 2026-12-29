using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>Something small that stands on the ground, and is only there to be looked at.</summary>
/// <param name="IsLeafy">It is the colour of the grass there, or for a stone the colour of the rock.</param>
internal readonly record struct Sprig(string Name, bool IsLeafy, bool IsStone = false);

/// <summary>Which of those stands where. It is the same for everyone, and gone as soon as anybody digs there.</summary>
internal static class Undergrowth
{
    /// <summary>Out of a hundred squares, how many have what.</summary>
    private static readonly Dictionary<Biome, (int Share, string[] Any)[]> Growing = new()
    {
        [Biome.Meadow] = [(34, Tall), (20, Low), (7, ["flower/0", "flower/1"]), (3, ["bush/1", "bush/2"]), (2, ["bush/0"]), (2, ["berry/1", "berry/2"]), (2, Stones)],
        [Biome.Woods] = [(16, Tall), (16, Low), (12, ["fern"]), (6, ["shroom/0", "shroom/1", "shroom/4"]), (6, ["bush/0", "bush/1"]), (3, ["berry/1", "berry/2"]), (1, ["log"]), (2, ["stump"]), (2, Stones)],
        [Biome.Dunes] = [(6, Low), (5, Stones), (1, ["stone/3"])],
        [Biome.Marsh] = [(26, Tall), (16, ["reed/0", "reed/1"]), (6, ["fern"]), (4, ["shroom/0", "shroom/1"]), (1, ["log"])],
        [Biome.Highlands] = [(14, Tall), (22, Low), (8, Stones), (2, ["stone/3"]), (2, ["bush/2"])],
        [Biome.Frost] = [(5, Low), (6, Stones), (1, ["stone/3"]), (1, ["stump"])],
        [Biome.Glowcaps] = [(14, Low), (24, ["shroom/0", "shroom/1", "shroom/2", "shroom/3", "shroom/4"]), (6, ["fern"])],
        [Biome.Ashes] = [(3, Low), (8, Stones), (2, ["stone/3"]), (1, ["log"]), (2, ["stump"])],
        [Biome.Shards] = [(12, Low), (10, Stones), (2, ["stone/3"])],
        [Biome.Badlands] = [(8, Low), (8, Stones), (2, ["stone/3"])],
    };

    private static string[] Tall => ["tuft/0", "tuft/1", "tuft/2", "tuft/3", "tuft/4", "tuft/5"];
    private static string[] Low => ["tuft/6", "tuft/7", "tuft/8"];
    private static string[] Stones => ["stone/0", "stone/1", "stone/2"];

    /// <summary>What stands on the ground in a column, if anything does.</summary>
    /// <param name="cover">What the top of the ground is there. Hardly anything grows out of sand or snow.</param>
    public static Sprig? At(int x, Biome biome, Tile cover)
    {
        var roll = Noise.Hash(14, Land.Around(x), 3);
        var at = (int)(roll % 100);
        foreach (var (share, any) in Growing[biome])
        {
            if ((at -= share) >= 0) continue;
            var name = any[(roll >> 8) % (uint)any.Length];
            var isStone = name.StartsWith("stone", StringComparison.Ordinal);
            if (cover != Tile.Turf && !isStone && name is not ("log" or "stump")) return null;
            return new Sprig(name, name[..2] is "tu" or "bu" or "fe", isStone);
        }
        return null;
    }
}
