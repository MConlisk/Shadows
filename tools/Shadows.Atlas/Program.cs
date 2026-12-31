using System.Diagnostics;
using Shadows.Atlas;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

// atlas <out.png> <first column> <columns> <first row> <rows> <combination> [<combination> ...]
// Draws the same stretch of each dimension, one under another. A world other than the first is <column>@<seed>.
if (args.Length < 6)
{
    Console.Error.WriteLine("atlas <out.png> <first column> <columns> <first row> <rows> <combination> [<combination> ...]");
    return 2;
}

var from = args[1].Split('@');
var (left, wide, top, tall) = (int.Parse(from[0]), int.Parse(args[2]), int.Parse(args[3]), int.Parse(args[4]));
var ids = args[5..].Select(DimensionId.Parse).ToArray();
const int gap = 6;
var land = new Land(from.Length > 1 ? ulong.Parse(from[1]) : 1);
var picture = new Picture(wide, ids.Length * (tall + gap));
var clock = Stopwatch.StartNew();

for (var n = 0; n < ids.Length; n++)
{
    var survey = land.Survey(ids[n]);
    var at = n * (tall + gap);
    Parallel.For(0, wide, x =>
    {
        var column = land.Raise(survey, left + x);
        for (var y = 0; y < tall; y++) picture.Set(x, at + y, Ink(column, top + y));
    });
}
picture.Save(args[0]);
Console.WriteLine($"{ids.Length} x {wide} columns in {clock.ElapsedMilliseconds} ms");
return 0;

static (byte, byte, byte) Ink(Column c, int row) => c[row] switch
{
    Tile.Air when row < 262 && row % 8 < 6 && row > 254 => c.Ground.Biome switch { Biome.Meadow => (110, 200, 80), Biome.Woods => (20, 110, 40), Biome.Dunes => (240, 210, 120), Biome.Marsh => (100, 120, 60), Biome.Highlands => (130, 130, 140), Biome.Frost => (255, 255, 255), Biome.Glowcaps => (220, 90, 140), Biome.Ashes => (50, 40, 50), Biome.Shards => (120, 230, 255), _ => (210, 90, 50) },
    Tile.Air => row > c.Surface ? ((byte)34, (byte)30, (byte)40) : ((byte)172, (byte)205, (byte)226),
    Tile.Turf => (92, 158, 66),
    Tile.Dirt => (128, 92, 62),
    Tile.Sand => (222, 200, 138),
    Tile.Snow => (240, 246, 252),
    Tile.Ash => (70, 66, 74),
    Tile.Clay => (190, 96, 60),
    Tile.Stone => (126, 126, 132),
    Tile.Deepstone => (78, 78, 94),
    Tile.Bedrock => (24, 24, 28),
    Tile.Coal => (44, 44, 48),
    Tile.Copper => (214, 122, 66),
    Tile.Iron => (206, 176, 156),
    Tile.Silver => (226, 232, 242),
    Tile.Gold => (250, 206, 60),
    Tile.Crystal => (160, 96, 240),
    Tile.Water => (58, 112, 190),
    Tile.Obsidian => (26, 22, 38),
    Tile.Lava => (232, 92, 26),
    Tile.Trunk => c.TreeKind switch { Trees.Cactus => (60, 140, 70), Trees.Cap => (200, 90, 90), Trees.Crystal => (150, 220, 250), Trees.Willow => (90, 110, 50), Trees.Pine => (30, 80, 60), _ => (92, 62, 40) },
    _ => (255, 0, 255),
};
