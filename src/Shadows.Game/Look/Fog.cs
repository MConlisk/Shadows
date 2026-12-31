using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>
/// What hangs over whatever can't be made out, because something is in the way or it is too dark: a dim and fuzzy picture of
/// how it was when it last could be. No beast or person is ever in it, and nothing done there since.
/// </summary>
internal sealed class Fog(GraphicsDevice device, SpriteBatch batch, Sheet sheet, Art art, Blocks blocks, Vision vision, Lighting lighting) : IDisposable
{
    private const int U = Sheet.Unit;
    /// <summary>Darker than this and nothing can be made out, and brighter than this and everything can.</summary>
    private const float Black = 0.05f, Clear = 0.26f;
    /// <summary>With at least this much light on it, whatever is seen is remembered.</summary>
    private const float Plain = 0.14f;

    /// <summary>How much of the picture shows through.</summary>
    public static readonly Color Ink = Color.White * 0.42f;

    private static readonly Color Corrupted = new(84, 40, 128), Overcast = new(34, 10, 62);

    private static readonly BlendState Mask = new()
    {
        ColorSourceBlend = Blend.Zero, ColorDestinationBlend = Blend.SourceColor,
        AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.SourceAlpha,
    };

    private readonly Dictionary<Spot, Tile> _passing = [];
    private readonly List<(Spot Square, Tile Tile)> _mover = [];
    private readonly List<(int X, int Row, Glimpse What)> _over = [];
    private float[] _need = [];
    private Glimpse[] _seen = [];
    private Color[] _texels = [];
    private Texture2D? _mask;
    private RenderTarget2D? _sharp, _half, _soft;

    /// <summary>Two points a square, to be stretched smooth.</summary>
    public Texture2D Picture => _soft ?? throw new InvalidOperationException("Nothing has been painted yet.");

    /// <summary>Takes note of everything that can be made out.</summary>
    /// <param name="carried">Every block of every machine there is, those of each one after the other.</param>
    public void Remember(Recollection seen, Journey journey, Rectangle at, IReadOnlyList<Carried> carried)
    {
        _passing.Clear();
        for (var (from, to) = (0, 0); from < carried.Count; from = to)
        {
            var (machine, isSeen) = (carried[from].Machine, false);
            _mover.Clear();
            for (; to < carried.Count && carried[to].Machine == machine; to++)
            {
                var square = carried[to].Rest;
                _mover.Add((square, carried[to].Tile));
                if (!carried[to].IsResting) _passing[square] = carried[to].Tile;
                isSeen |= at.Contains(square.X, square.Row) && IsPlain(square.X, square.Row);
            }
            if (isSeen) seen.Follow(machine.Number, machine.Dimension, _mover, x => Land.Around(x - at.X) is var off && off < at.Width && journey.Curtain.At(at.X + off) == machine.Dimension);
        }
        for (var x = at.Left; x < at.Right; x++)
        {
            var column = journey.ColumnAt(x);
            for (var row = Math.Max(0, at.Top); row < at.Bottom; row++)
                if (IsPlain(x, row))
                    seen.See(column.Dimension, x, row, Glimpse.Of(column, row, column[row] == Tile.Lamp && journey.IsLit(new Spot(x, row)), _passing.GetValueOrDefault(new Spot(x, row))));
        }
    }

    private static bool IsOut(Column column, int row) => row < column.Surface && !column.IsIndoors(row) && !column.FittingAt(row).HasWall && !column[row].IsSolid();

    private bool IsPlain(int x, int row) => vision.Reaches(x, row) && lighting[x, row] >= Plain;

    /// <summary>Paints whatever is remembered of the squares that can't be made out. Leaves nothing set to draw on.</summary>
    /// <param name="goneAt">How corrupted a column is, 0 to 1. Whatever is remembered there, it is remembered darkly.</param>
    /// <param name="skyGoneAt">How corrupted the sky over it is.</param>
    public void Paint(Recollection seen, Journey journey, Rectangle at, Func<int, Palette> paletteAt, Func<int, float> goneAt, Func<int, float> skyGoneAt)
    {
        Prepare(at);
        for (var cx = 0; cx < at.Width; cx++)
        {
            var (id, column) = (journey.Curtain.At(at.X + cx), journey.ColumnAt(at.X + cx));
            for (var cy = 0; cy < at.Height; cy++)
            {
                var (x, row) = (at.X + cx, at.Y + cy);
                var lit = Math.Clamp((lighting[x, row] - Black) / (Clear - Black), 0, 1);
                // The shape of the land can be seen from anywhere, so nobody has to remember that.
                (_need[cy * at.Width + cx], _seen[cy * at.Width + cx]) = (IsOut(column, row) ? 0 : 1 - vision[x, row] * lit, seen[id, x, row]);
            }
        }
        for (var cx = 0; cx < at.Width; cx++)
        {
            // By night it is remembered as a night, though never as dark as one.
            var day = Color.Lerp(Color.Lerp(paletteAt(at.X + cx).Daylight, Color.White, 0.3f), Corrupted, goneAt(at.X + cx));
            for (var cy = 0; cy < at.Height; cy++) _texels[cy * at.Width + cx] = day * (_need[cy * at.Width + cx] * Around(at, cx, cy));
        }
        _mask!.SetData(_texels);

        device.SetRenderTarget(_sharp);
        device.Clear(Color.Transparent);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        _over.Clear();
        for (var cx = 0; cx < at.Width; cx++)
        {
            var p = paletteAt(at.X + cx);
            var skyGone = skyGoneAt(at.X + cx);
            for (var cy = 0; cy < at.Height; cy++)
                if (_seen[cy * at.Width + cx] is { IsSeen: true } glimpse && IsNeeded(at, cx, cy)) Draw(glimpse, at, at.X + cx, at.Y + cy, p, skyGone);
        }
        // Engines and benches are bigger than their squares, so whatever is around them has to be there first.
        foreach (var (x, row, what) in _over) DrawOver(what, at, x, row, paletteAt(x));
        batch.End();
        batch.Begin(SpriteSortMode.Deferred, Mask, SamplerState.LinearClamp);
        batch.Draw(_mask, _sharp!.Bounds, Color.White);
        batch.End();

        // Halved and halved again. Each point is then what sixteen were, and the edges of things run into each other.
        Shrink(_sharp, _half!);
        Shrink(_half!, _soft!);
    }

    public void Dispose()
    {
        _mask?.Dispose();
        _sharp?.Dispose();
        _half?.Dispose();
        _soft?.Dispose();
    }

    private void Prepare(Rectangle at)
    {
        if (_mask is not null && _mask.Width == at.Width && _mask.Height == at.Height) return;
        Dispose();
        (_need, _seen, _texels, _mask) = (new float[at.Width * at.Height], new Glimpse[at.Width * at.Height], new Color[at.Width * at.Height], new Texture2D(device, at.Width, at.Height));
        RenderTarget2D Of(int unit) => new(device, at.Width * unit, at.Height * unit);
        (_sharp, _half, _soft) = (Of(U), Of(U / 2), Of(U / 4));
    }

    /// <summary>
    /// How firmly a square is remembered, from what is remembered around it. The middle of the sky ends nowhere, so where
    /// memory of it does it fades. A wall has nothing known behind it, and is as firm as any.
    /// </summary>
    private float Around(Rectangle at, int cx, int cy)
    {
        if (_seen[cy * at.Width + cx] is not { IsSeen: true } middle) return 0;
        if (middle.Tile.IsDark()) return 1;
        var (known, all) = (0, 0);
        for (var y = Math.Max(0, cy - 2); y <= Math.Min(at.Height - 1, cy + 2); y++)
            for (var x = Math.Max(0, cx - 2); x <= Math.Min(at.Width - 1, cx + 2); x++)
            {
                if (_seen[y * at.Width + x].IsSeen) known++;
                all++;
            }
        // Behind a wall there is nothing known either, and that takes nothing from the room in front of it.
        return Math.Clamp((known / (float)all - 0.3f) / 0.4f, 0, 1);
    }

    /// <summary>Whether a square shows in the fog at all, or runs into one that does.</summary>
    private bool IsNeeded(Rectangle at, int cx, int cy)
    {
        for (var y = Math.Max(0, cy - 1); y <= Math.Min(at.Height - 1, cy + 1); y++)
            for (var x = Math.Max(0, cx - 1); x <= Math.Min(at.Width - 1, cx + 1); x++) if (_need[y * at.Width + x] > 0) return true;
        return false;
    }

    private void Shrink(Texture2D from, RenderTarget2D to)
    {
        device.SetRenderTarget(to);
        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp);
        batch.Draw(from, to.Bounds, Color.White);
        batch.End();
    }

    private void Draw(Glimpse what, Rectangle at, int x, int row, in Palette p, float skyGone)
    {
        var (px, py) = ((x - at.X) * U, (row - at.Y) * U);
        var isOpen = !what.Tile.IsSolid();
        if (isOpen || what.Tile is Tile.Glass or Tile.Door)
        {
            if (what.IsIndoors || what.Fitting.HasWall) Lay(art.Wall(what.IsIndoors ? "wall/inner" : "wall/boards", x, row), Scene.BoardsOf(what.IsIndoors));
            else if (what.IsUnder) Lay(art.Back(x, row), Blocks.Dim(p.Earth, 0.56f));
            else batch.Draw(sheet.Texture, new Rectangle(px, py, U, U), Sheet.White, Color.Lerp(Color.Lerp(p.SkyTop, p.SkyLow, Math.Clamp((row - 300) / 84f, 0, 1)), Overcast, skyGone));
        }
        if (what.Fitting.Part is var part && part != Part.None)
        {
            if (part.IsGenerator() || part == Part.Grinder) _over.Add((x, row, what));
            else if (part == Part.WallTrack) Put(Sheet.TrackHub, Color.White);
            else if (part == Part.GroundTrack) batch.Draw(sheet.Texture, new Rectangle(px, py + U - 2, U, 2), Sheet.White, new Color(150, 146, 140));
            else Put(Sheet.Of(part, what.Fitting.IsOn), Color.White);
        }
        switch (what.Tile)
        {
            case Tile.Air: break;
            case Tile.Water: batch.Draw(sheet.Texture, new Rectangle(px, py, U, U), Sheet.White, p.Water * 0.72f); break;
            case Tile.Trunk:
                blocks.DrawPost(row, new Vector2(px, py), Color.White);
                break;
            default:
                if (what.Tile.IsBench()) _over.Add((x, row, what));
                else blocks.Draw(what.Tile, x, row, p, new Vector2(px + U / 2, py + U / 2), new Pose { IsOther = what.Tile == Tile.Lamp && !what.IsLit });
                break;
        }

        void Put(Rectangle from, Color ink) => batch.Draw(sheet.Texture, new Vector2(px, py), from, ink);
        void Lay(Rectangle from, Color ink) => batch.Draw(art.Texture, new Vector2(px, py), from, ink, 0, Vector2.Zero, Art.Scale, SpriteEffects.None, 0);
    }

    private void DrawOver(Glimpse what, Rectangle at, int x, int row, in Palette p)
    {
        if (what.Tile.IsBench()) blocks.Draw(what.Tile, x, row, p, new Vector2((x - at.X) * U + U / 2, (row - at.Y) * U + U / 2), new Pose());
        else Icons.DrawEngine(batch, sheet, what.Fitting.Part, new Vector2((x - at.X) * U - U / 2, (row - at.Y) * U - U), 0);
    }
}
