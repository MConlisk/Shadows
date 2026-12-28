using System.Diagnostics;
using Shadows.Atlas;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

// atlas <out.png> <first column> <columns> <first row> <rows> <combination> [<combination> ...]
// Draws the same stretch of each dimension, one under another.
if (args.Length < 6)
{
    Console.Error.WriteLine("atlas <out.png> <first column> <columns> <first row> <rows> <combination> [<combination> ...]");
    return 2;
}

var (left, wide, top, tall) = (int.Parse(args[1]), int.Parse(args[2]), int.Parse(args[3]), int.Parse(args[4]));
var ids = args[5..].Select(DimensionId.Parse).ToArray();
const int gap = 6;
var land = new Land(1);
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
    Tile.Air => row > c.Surface ? ((byte)34, (byte)30, (byte)40) : ((byte)172, (byte)205, (byte)226),
    Tile.Turf => (92, 158, 66),
    Tile.Dirt => (128, 92, 62),
    Tile.Sand => (222, 200, 138),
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
    Tile.Trunk => (92, 62, 40),
    _ => (255, 0, 255),
};
