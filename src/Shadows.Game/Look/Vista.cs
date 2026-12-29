using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>A bit of land with sky over it, for somebody to stand in on a panel.</summary>
internal sealed class Vista(SpriteBatch batch, Sheet sheet, Art art)
{
    /// <param name="ground">How far down its grass is.</param>
    /// <param name="zoom">How many times as large as it is drawn.</param>
    /// <param name="tree">What grows there, if anything does, and how far across.</param>
    public void Draw(Rectangle place, int ground, int zoom, in Palette p, (int Kind, int X)? tree = null)
    {
        batch.Draw(sheet.Texture, place, Sheet.White, p.SkyTop);
        batch.Draw(sheet.Texture, new Rectangle(place.X, place.Y, place.Width, ground - place.Y), Sheet.Fade, p.SkyLow);
        var far = Color.Lerp(p.Grass, p.SkyLow, 0.55f);
        for (var x = 0; x < place.Width; x += 2)
        {
            var hill = (int)((0.18f + 0.06f * MathF.Sin(x * 0.031f + 1) + 0.035f * MathF.Sin(x * 0.083f)) * (ground - place.Y));
            batch.Draw(sheet.Texture, new Rectangle(place.X + x, ground - hill, 2, hill), Sheet.White, far);
        }
        if (tree is var (kind, middle))
        {
            var (grown, leaf) = (art.Tree(kind, 6, 1), p.LeafOf(kind));
            var foot = new Point(place.X + middle, ground + zoom);
            if (grown.Leaf is { } leaves) Within(place, foot, leaves, zoom, Blocks.Lift(leaf, 1.2f));
            Within(place, foot, grown.Wood, zoom, Color.White);
        }
        var square = Art.Unit * zoom;
        for (var x = 0; x * square < place.Width; x++)
            for (var down = 0; down * square < place.Bottom - ground; down++)
            {
                var at = new Rectangle(place.X + x * square, ground + down * square, square, square);
                Cut(place, at, art.Ground(down == 0 ? Tile.Turf : Tile.Dirt, down == 0 ? 1 : 0, x, down), Blocks.InkOf(Tile.Dirt, p, false));
                if (down == 0) Cut(place, at, art.Cover(false, false, false, x), Blocks.CoverInk(Tile.Turf, p));
            }
    }

    /// <summary>Something that grows there, with its foot in the ground.</summary>
    public void Plant(Rectangle place, string name, int x, int ground, int zoom, Color ink)
    {
        if (art.LeafOf(name) is { } leaf) Within(place, new Point(place.X + x, ground), leaf, zoom, ink);
        Within(place, new Point(place.X + x, ground), art[name], zoom, art.LeafOf(name) is null ? ink : Color.White);
    }

    private void Within(Rectangle place, Point foot, Rectangle from, int zoom, Color ink) =>
        Cut(place, new Rectangle(foot.X - from.Width * zoom / 2, foot.Y - from.Height * zoom, from.Width * zoom, from.Height * zoom), from, ink);

    /// <summary>As much of a picture as there is room for.</summary>
    private void Cut(Rectangle place, Rectangle whole, Rectangle from, Color ink)
    {
        var shown = Rectangle.Intersect(place, whole);
        if (shown.Width <= 0 || shown.Height <= 0) return;
        batch.Draw(art.Texture, shown, new Rectangle(
            from.X + (shown.X - whole.X) * from.Width / whole.Width, from.Y + (shown.Y - whole.Y) * from.Height / whole.Height,
            Math.Max(1, shown.Width * from.Width / whole.Width), Math.Max(1, shown.Height * from.Height / whole.Height)), ink);
    }
}
