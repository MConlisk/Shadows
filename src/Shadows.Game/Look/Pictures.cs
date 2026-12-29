using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>Small pictures of the places in snapshots, painted from the land as this computer knows it.</summary>
internal sealed class Pictures(GraphicsDevice device) : IDisposable
{
    public const int Wide = 56, Tall = 20;
    /// <summary>Rows of it over the feet of whoever took it.</summary>
    private const int Over = 14;
    /// <summary>How near them a cave has to be to show. The rest is for whoever goes and looks.</summary>
    private const int Near = 9;

    private static readonly Color Hollow = new(26, 23, 34), Room = new(64, 48, 40), Plank = new(156, 108, 66), Bark = new(92, 62, 40), Glow = new(255, 222, 140), Sand = new(222, 200, 138);

    private readonly Dictionary<Snapshot, Texture2D> _painted = [];
    private bool _hasPainted;

    /// <summary>The picture of a snapshot, or null if it isn't ready. There is one new one a frame at most, or opening an album would be a jolt.</summary>
    public Texture2D? Of(Snapshot snapshot, Lands lands, Func<Core.Dimensions.DimensionId, Palette> paletteOf)
    {
        if (_painted.TryGetValue(snapshot, out var made) || _hasPainted) return made;
        _hasPainted = true;
        return _painted[snapshot] = Paint(snapshot, lands, paletteOf(snapshot.Dimension));
    }

    /// <summary>To be called once a frame.</summary>
    public void Next() => _hasPainted = false;

    /// <summary>Forgets them all, so that they are painted as things are now.</summary>
    public void Clear()
    {
        foreach (var picture in _painted.Values) picture.Dispose();
        _painted.Clear();
    }

    public void Dispose() => Clear();

    private Texture2D Paint(Snapshot snapshot, Lands lands, Palette p)
    {
        var ink = new Color[Wide * Tall];
        Column At(int x) => lands.At(snapshot.Dimension, snapshot.X - Wide / 2 + x);
        for (var x = 0; x < Wide; x++)
        {
            var column = At(x);
            for (var y = 0; y < Tall; y++) ink[y * Wide + x] = InkOf(column, x, y);
        }
        // Leaves last, over whatever stands beside the tree.
        for (var x = -3; x < Wide + 3; x++)
        {
            var column = At(x);
            for (var row = column.Surface - 1; row > 0 && column[row] == Tile.Trunk; row--)
                if (column.HasCrownAt(row))
                    for (var dy = -3; dy <= 1; dy++)
                        for (var dx = -3; dx <= 3; dx++)
                            if (dx * dx + (dy + 1) * (dy + 1) * 2 < 9 && x + dx is >= 0 and < Wide && row - snapshot.Row + Over + dy is var y && y is >= 0 and < Tall)
                                ink[y * Wide + x + dx] = Under(Color.Lerp(p.Leaf, Color.Black, dy == 1 || dx == 3 ? 0.25f : 0), 1);
        }
        var picture = new Texture2D(device, Wide, Tall);
        picture.SetData(ink);
        return picture;

        Color InkOf(Column column, int x, int y)
        {
            var row = snapshot.Row - Over + y;
            var tile = column[row];
            var depth = row - column.Surface;
            var isNear = (x - Wide / 2) * (x - Wide / 2) + (y - Over) * (y - Over) < Near * Near;
            var isOpen = tile is Tile.Air;
            if (isOpen && column.IsIndoors(row)) return Room;
            if (isOpen && depth < 0) return Color.Lerp(Color.Lerp(p.SkyTop, p.SkyLow, y / (float)Over), p.Haze, p.HazeDepth * 0.6f * y / Tall);
            if (isOpen && isNear) return Hollow;
            var plain = tile switch
            {
                Tile.Turf => p.Grass,
                Tile.Dirt => p.Earth,
                Tile.Sand => Sand,
                Tile.Water => p.Water,
                Tile.Trunk or Tile.Ladder => Bark,
                Tile.Lamp or Tile.ClaimStone => Glow,
                Tile.Glass => Color.Lerp(p.SkyLow, Color.White, 0.3f),
                Tile.Deepstone => p.DeepRock,
                Tile.Stone or Tile.Brick or Tile.BoundBrick when !column.IsNatural(row) || column.IsIndoors(row - 1) || column.IsIndoors(row + 1) || depth < 0 => Color.Lerp(p.Rock, Color.White, 0.25f),
                _ when tile.IsNaturalGround() => p.Rock,
                _ => Plank,
            };
            return tile is Tile.Lamp or Tile.ClaimStone ? plain : Under(plain, depth <= 0 ? 1 : Math.Max(0.4f, 1 - depth * 0.05f));
        }

        // As light as the day there is, and a little more, or a night would be only a dark square.
        Color Under(Color ink, float share) => new(ink.ToVector3() * Color.Lerp(p.Daylight, Color.White, 0.35f).ToVector3() * share);
    }
}

file static class Ground
{
    /// <summary>Rock, whatever there is in it. What that is has to be found by digging.</summary>
    public static bool IsNaturalGround(this Tile tile) => tile is Tile.Air or Tile.Stone or Tile.Bedrock or Tile.Coal or Tile.Copper or Tile.Iron or Tile.Silver or Tile.Gold or Tile.Crystal;
}
