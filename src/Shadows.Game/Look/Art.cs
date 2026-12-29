using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>There is none of the art in this build.</summary>
internal sealed class ArtMissingException(string what) : Exception(
    $"This build of the game has no {what} in it. The art comes out of packs that can't be handed out with the code: put their zips in a folder called art and run tools/Shadows.Art, and then build the game again.");

/// <summary>A tree: the wood of it, the leaves if they are another colour somewhere else, and how much of it there is in units.</summary>
internal readonly record struct TreePicture(Rectangle Wood, Rectangle? Leaf)
{
    public float Wide => Wood.Width / (float)View.Fine;
    public float Tall => Wood.Height / (float)View.Fine;
}

/// <summary>
/// What the land is drawn with, two pixels to a unit. tools/Shadows.Art cuts it out of the packs. Whatever a dimension gives
/// its own colour to is in greys.
/// </summary>
internal sealed class Art : IDisposable
{
    /// <summary>What to draw any of it at.</summary>
    public const float Scale = 1f / View.Fine;
    /// <summary>Pixels to a square.</summary>
    public const int Unit = Sheet.Unit * View.Fine;

    private readonly Pieces _all;
    private readonly Rectangle _soil, _sand, _rock, _back, _fray, _grass, _snow, _water, _ore;
    private readonly TreePicture[][] _trees;

    public Art(GraphicsDevice device)
    {
        _all = new Pieces(device, "land");
        (_soil, _sand, _rock, _back, _fray, _grass, _snow, _water, _ore) = (this["soil"], this["sand"], this["rock"], this["back"], this["fray"], this["grass"], this["snow"], this["water"], this["ore"]);
        // In the order of the kinds there are.
        _trees = [.. new[] { "oak", "pine", "bare", "cap", "crystal", "cactus", "willow" }.Select(kind =>
            Enumerable.Range(0, 3).Where(n => _all.Find($"{kind}/{n}") is not null).Select(n => new TreePicture(this[$"{kind}/{n}"], LeafOf($"{kind}/{n}"))).ToArray())];
    }

    public Texture2D Texture => _all.Texture;

    public Rectangle this[string name] => _all[name];

    /// <summary>The part of something that is the colour of the grass or the leaves there, for what has wood or berries or flowers as well.</summary>
    public Rectangle? LeafOf(string name) => _all.Find($"{name}/leaf");

    /// <summary>A square of ground.</summary>
    /// <param name="open">Which of the squares round it are open, a bit to each, going round from the one above.</param>
    public Rectangle Ground(Tile tile, int open, int x, int row) =>
        At(tile is Tile.Sand or Tile.Snow or Tile.Clay ? _sand : IsEarth(tile) ? _soil : _rock, open % 16 * 4 + (x & 1) + 2 * (row & 1), open / 16);

    public static bool IsEarth(Tile tile) => tile is Tile.Dirt or Tile.Turf || tile.IsLoose();

    /// <summary>What there is behind a cave.</summary>
    public Rectangle Back(int x, int row) => At(_back, x & 1, row & 1);

    /// <summary>What lies over a square from one side of it: 0 from the west, and then on round.</summary>
    public Rectangle Fray(int side) => At(_fray, side, 0);

    /// <summary>What grows or lies on a square of ground.</summary>
    public Rectangle Cover(bool isSnow, bool isWestEnd, bool isEastEnd, int x) => At(isSnow ? _snow : _grass, (isWestEnd ? 1 : 0) + (isEastEnd ? 2 : 0) + 4 * (x & 1), 0);

    /// <summary>What of that hangs over into the square beside it.</summary>
    public Rectangle Overhang(bool isSnow, bool isFromWest) => At(isSnow ? _snow : _grass, isFromWest ? 8 : 9, 0);

    /// <summary>A square of something that goes on for ever, two squares across and two down.</summary>
    public Rectangle Wall(string name, int x, int row) => At(this[name], x & 1, row & 1);

    /// <summary>One of three moments of the top of some water, or what is under that.</summary>
    public Rectangle Water(int? moment, int x, int row) => At(_water, (moment ?? 3) * 2 + (x & 1), moment is null ? row & 1 : 0);

    public Rectangle Ore(uint roll) => At(_ore, (int)(roll & 3), 0);

    /// <summary>The tree to draw for one with so many squares of trunk.</summary>
    public TreePicture Tree(int kind, int trunk, uint roll)
    {
        var all = _trees[Math.Clamp(kind, 0, _trees.Length - 1)];
        // There are two small oaks, for no better reason than that two sorts of tree are better than one.
        if (kind == Trees.Oak) return trunk > 6 ? all[2] : all[roll & 1];
        return all.MinBy(t => Math.Abs(t.Wood.Height - (trunk + 3) * Unit));
    }

    public void Dispose() => _all.Dispose();

    private static Rectangle At(Rectangle all, int x, int y) => new(all.X + x * Unit, all.Y + y * Unit, Unit, Unit);

}
