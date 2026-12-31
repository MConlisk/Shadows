using Shadows.Core.Dimensions;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

/// <summary>A house to build: # wood, . cleared, and a doorway on the left.</summary>
internal static class House
{
    public const int Wide = 22;
    public static readonly string[] Plan =
    [
        "    ##############    ",
        "  ###............###  ",
        " ##................## ",
        " #..................# ",
        " #..................# ",
        " #..................# ",
        " ...................# ",
        " ...................# ",
        " ...................# ",
        "######################",
    ];

    /// <summary>Somewhere the ground is level enough that a house on it looks the way a player would build one.</summary>
    public static int LevelGround(Lands lands, DimensionId id, int from = 20) =>
        Enumerable.Range(from, 3000).First(x =>
        {
            if (lands.Sites.In(id).Any(s => !s.IsUnder && s.IsNear(x, 60))) return false;
            var rows = Enumerable.Range(x - 6, Wide + 12).Select(c => lands.At(id, c)).ToArray();
            return rows.Max(c => c.Surface) - rows.Min(c => c.Surface) <= 2 && rows.All(c => c[c.Surface].IsSolid() && c[c.Surface - 1] != Tile.Water);
        });

    /// <summary>Builds it square by square and returns the row of its floor.</summary>
    public static int Build(Lands lands, DimensionId id, int x)
    {
        var floor = Enumerable.Range(x, Wide).Select(c => lands.At(id, c).Surface).Order().ElementAt(Wide / 2);
        foreach (var (c, r, tile) in Squares()) lands.Change(id, x + c, floor - Plan.Length + 1 + r, tile);
        return floor;
    }

    public static IEnumerable<(int C, int R, Tile Tile)> Squares() =>
        from r in Enumerable.Range(0, Plan.Length)
        from c in Enumerable.Range(0, Wide)
        where Plan[r][c] != ' '
        select (c, r, Plan[r][c] == '#' ? Tile.Wood : Tile.Air);
}
