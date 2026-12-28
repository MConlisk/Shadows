using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>Draws the land. Every column wears its own dimension's colours, so shadow is visible as you cross it.</summary>
internal sealed class Scene(GraphicsDevice device, SpriteBatch batch, Sheet sheet) : IDisposable
{
    /// <summary>Columns over which the sky eases from one dimension's to the next.</summary>
    private const int Blend = 7;
    private const int U = Sheet.Unit;

    private static readonly BlendState Multiply = new()
    {
        ColorSourceBlend = Microsoft.Xna.Framework.Graphics.Blend.DestinationColor, ColorDestinationBlend = Microsoft.Xna.Framework.Graphics.Blend.Zero,
        AlphaSourceBlend = Microsoft.Xna.Framework.Graphics.Blend.Zero, AlphaDestinationBlend = Microsoft.Xna.Framework.Graphics.Blend.One,
    };

    private readonly Lighting _lighting = new(device);
    private readonly Dictionary<DimensionId, Palette> _palettes = [];
    private RenderTarget2D? _land;

    public void Draw(RenderTarget2D to, Journey journey, ClaimBook claims, View view, IEnumerable<(Stranger Who, float Clarity)> strangers, Spot? aim, double time)
    {
        var (left, top) = (View.FloorTile(view.Corner.X) - 1, View.FloorTile(view.Corner.Y) - 1);
        var (wide, tall) = (view.Size.X / U + 3, view.Size.Y / U + 3);
        if (_land is null || _land.Bounds.Size != view.Size)
        {
            _land?.Dispose();
            _land = new RenderTarget2D(device, view.Size.X, view.Size.Y);
        }
        if (_palettes.Count > 400) _palettes.Clear();
        var soft = Enumerable.Range(left, wide).Select(x => SoftPalette(journey, x)).ToArray();
        var body = journey.Body;

        _lighting.Shine(journey, left, top, wide, tall, x => PaletteOf(journey.Curtain.At(x)),
            [(body.Column, (int)Math.Floor(body.Feet - 1.4), Lighting.LanternAt(1.9f))]);

        device.SetRenderTarget(_land);
        device.Clear(Color.Transparent);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        for (var x = left; x < left + wide; x++) DrawColumn(journey, view, x, top, tall, time);
        foreach (var (who, clarity) in strangers) DrawStranger(who, clarity, view, body, time);
        DrawFigure(view, body.X, body.Feet, body.Facing, FrameOf(body), new Color(86, 104, 134), 1);
        if (journey.Digging is { } dig) Put(view, Sheet.Cracks(dig.Share), dig.Spot.X, dig.Spot.Row, Color.White);
        batch.End();

        batch.Begin(SpriteSortMode.Deferred, Multiply, SamplerState.LinearClamp);
        batch.Draw(_lighting.Picture, new Rectangle(left * U - view.Corner.X, top * U - view.Corner.Y, wide * U, tall * U), Color.White);
        batch.End();

        device.SetRenderTarget(to);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        DrawSky(view, soft, left, time);
        batch.Draw(_land, Vector2.Zero, Color.White);
        for (var n = 0; n < wide; n++)
        {
            var p = soft[n];
            // Mist pools on the ground and thins with height. None of it gets below.
            var ground = journey.ColumnAt(left + n).Surface * U - view.Corner.Y;
            if (p.HazeDepth > 0) batch.Draw(sheet.Texture, new Rectangle((left + n) * U - view.Corner.X, ground - 260, U, 260), Sheet.Fade, p.Haze * (p.HazeDepth * 0.7f));
        }
        for (var x = left; x < left + wide; x++) DrawBorder(journey, claims, view, x, time);
        foreach (var (who, clarity) in strangers) DrawAura(who, clarity, view, time);
        if (aim is { } spot) DrawAim(view, spot, journey);
        batch.End();
    }

    public Palette PaletteOf(DimensionId id)
    {
        if (!_palettes.TryGetValue(id, out var p)) _palettes[id] = p = Palette.Of(id);
        return p;
    }

    public void Dispose()
    {
        _lighting.Dispose();
        _land?.Dispose();
    }

    private Palette SoftPalette(Journey journey, int x)
    {
        var here = journey.Curtain.At(x);
        var mixed = PaletteOf(here);
        // The far edge of the ease decides whether there is anything to do: most of the time there isn't.
        if (journey.Curtain.At(x - Blend) == here && journey.Curtain.At(x + Blend) == here) return mixed;
        var n = 1;
        for (var off = -Blend; off <= Blend; off++) if (off != 0) mixed = Palette.Mix(mixed, PaletteOf(journey.Curtain.At(x + off)), 1f / ++n);
        return mixed;
    }

    private void DrawSky(View view, Palette[] soft, int left, double time)
    {
        var (w, h) = (view.Size.X, view.Size.Y);
        // The horizon stays with the ground and not the screen, so climbing shows more sky.
        var horizon = Math.Clamp(384 * U - view.Corner.Y, 0, h * 3);
        for (var n = 0; n < soft.Length; n++)
        {
            var x = (left + n) * U - view.Corner.X;
            batch.Draw(sheet.Texture, new Rectangle(x, 0, U, h), Sheet.White, soft[n].SkyTop);
            batch.Draw(sheet.Texture, new Rectangle(x, horizon - h, U, h), Sheet.Fade, soft[n].SkyLow);
            if (horizon < h) batch.Draw(sheet.Texture, new Rectangle(x, horizon, U, h - horizon), Sheet.White, soft[n].SkyLow);
        }
        Palette At(int x) => soft[Math.Clamp((x + view.Corner.X) / U - left, 0, soft.Length - 1)];

        for (var n = 0; n < 90; n++)
        {
            var (x, y) = ((int)(Noise.Unit(3, n, 0) * w), (int)(Noise.Unit(3, n, 1) * h * 0.7f));
            var glow = At(x).Stars * (0.45f + 0.4f * MathF.Sin((float)time * (0.6f + Noise.Unit(3, n, 2)) + n));
            if (glow > 0) batch.Draw(sheet.Texture, new Rectangle(x, y, 1, 1), Sheet.White, Color.White * glow);
        }
        var mid = At(w / 2);
        var sun = new Rectangle(w * 7 / 10, Math.Clamp(horizon - 190, 26, h), 24, 24);
        batch.Draw(sheet.Texture, sun, Sheet.Disc, Color.Lerp(new Color(255, 244, 214), new Color(226, 230, 246), mid.Stars) * (0.85f - 0.6f * mid.HazeDepth));

        Range(0.12f, 88, 74, 0.72f, 11);
        Range(0.26f, 50, 58, 0.45f, 12);

        void Range(float follow, int lift, int tall, float fade, ulong seed)
        {
            var shift = (int)MathF.Floor(view.Corner.X * follow);
            var foot = horizon - (int)((horizon - h * 0.62f) * (1 - follow) * 0.6f);
            for (var x = 0; x < w; x += 2)
            {
                var at = (x + shift) / 2 * 2;
                var peak = Noise.At(seed, at / 150f, 0.5f, 4096) * 0.7f + Noise.At(seed + 40, at / 47f, 0.5f, 4096) * 0.3f + Noise.At(seed + 80, at / 13f, 0.5f, 4096) * 0.08f;
                var y = foot - lift - (int)(peak * tall);
                var p = At(x);
                var ink = Color.Lerp(Color.Lerp(p.DeepRock, p.Leaf, 0.45f), Color.Lerp(p.SkyLow, p.SkyTop, 0.5f), fade + (1 - fade) * p.HazeDepth * 0.7f);
                batch.Draw(sheet.Texture, new Rectangle(x, y, 2, Math.Max(0, h - y)), Sheet.White, new Color(ink.ToVector3() * p.Daylight.ToVector3()));
            }
        }
    }

    private void DrawColumn(Journey journey, View view, int x, int top, int tall, double time)
    {
        var column = journey.ColumnAt(x);
        var (before, after) = (journey.ColumnAt(x - 1), journey.ColumnAt(x + 1));
        var p = PaletteOf(column.Dimension);
        var at = Land.Around(x);
        var paleStone = Color.Lerp(p.Rock, Color.White, 0.25f);
        for (var row = Math.Max(0, top); row < top + tall; row++)
        {
            var tile = column[row];
            var roll = Noise.Hash(9, at, row);
            var depth = row - column.Surface;
            if (!tile.IsSolid() && column.IsIndoors(row)) Put(view, Sheet.Planks(x + row / 3), x, row, new Color(96, 88, 92));
            else if (!tile.IsSolid() && depth >= 0 && tile != Tile.Water) Put(view, Sheet.Rock(roll), x, row, Dim(depth < 14 ? p.Earth : p.DeepRock, 0.52f));
            switch (tile)
            {
                case Tile.Air:
                    if (column[row + 1] == Tile.Turf)
                    {
                        var sway = (int)MathF.Round(MathF.Sin((float)time * 1.7f + x * 0.45f) * 0.6f);
                        batch.Draw(sheet.Texture, new Vector2(x * U - view.Corner.X + sway, row * U - view.Corner.Y), Sheet.Tuft(roll), p.Grass);
                    }
                    break;
                case Tile.Water:
                    var surface = column[row - 1] != Tile.Water;
                    var lap = surface ? 1 + (int)MathF.Round(MathF.Sin((float)time * 2 + x * 0.6f)) : 0;
                    batch.Draw(sheet.Texture, new Rectangle(x * U - view.Corner.X, row * U - view.Corner.Y + lap, U, U - lap), Sheet.White, p.Water * 0.72f);
                    if (surface) batch.Draw(sheet.Texture, new Rectangle(x * U - view.Corner.X, row * U - view.Corner.Y + lap, U, 1), Sheet.White, Color.Lerp(p.Water, Color.White, 0.6f));
                    break;
                case Tile.Trunk:
                    Put(view, Sheet.Trunk(roll), x, row, Color.White);
                    break;
                case Tile.Turf:
                    Put(view, Sheet.Earth(roll), x, row, p.Earth);
                    Put(view, Sheet.Sod(roll), x, row, p.Grass);
                    break;
                case Tile.Dirt: Put(view, Sheet.Earth(roll), x, row, p.Earth); break;
                case Tile.Sand: Put(view, Sheet.Sand(roll), x, row, Color.Lerp(new Color(228, 206, 148), p.Rock, 0.18f)); break;
                case Tile.Stone: Put(view, Sheet.Rock(roll), x, row, p.Rock); break;
                case Tile.Wood: Put(view, Sheet.Planks(x), x, row, Color.White); break;
                case Tile.ClaimStone: Put(view, Sheet.ClaimStone, x, row, Color.White); break;
                case Tile.Bedrock: Put(view, Sheet.Bedrock(roll), x, row, Color.White); break;
                default:
                    Put(view, Sheet.Rock(roll), x, row, depth > 270 || tile == Tile.Deepstone ? p.DeepRock : p.Rock);
                    if (!tile.IsOre()) break;
                    Put(view, Sheet.Ore(roll), x, row, Sheet.OreColour(tile));
                    Put(view, Sheet.Glint(roll), x, row, Color.Lerp(Sheet.OreColour(tile), Color.White, 0.55f));
                    break;
            }
            if (!tile.IsSolid()) continue;
            // An edge wherever land meets open space: lit above, dark below and beside.
            var (px, py) = (x * U - view.Corner.X, row * U - view.Corner.Y);
            var dark = Color.Black * 0.34f;
            if (!before[row].IsSolid()) batch.Draw(sheet.Texture, new Rectangle(px, py, 1, U), Sheet.White, dark);
            if (!after[row].IsSolid()) batch.Draw(sheet.Texture, new Rectangle(px + U - 1, py, 1, U), Sheet.White, dark);
            if (!column[row + 1].IsSolid()) batch.Draw(sheet.Texture, new Rectangle(px, py + U - 1, U, 1), Sheet.White, dark);
            if (tile != Tile.Turf && !column[row - 1].IsSolid()) batch.Draw(sheet.Texture, new Rectangle(px, py, U, 1), Sheet.White, paleStone * 0.4f);
        }
        DrawCrown(view, column, x, at, p);
    }

    private void DrawCrown(View view, Column column, int x, int at, in Palette p)
    {
        if (column[column.Surface - 1] != Tile.Trunk) return;
        var top = column.Surface - 1;
        while (column[top - 1] == Tile.Trunk) top--;
        if (column.Surface - top < 3) return;
        var ink = column.TreeKind == 2 ? Color.Lerp(p.Leaf, new Color(110, 84, 64), 0.6f) : p.Leaf;
        var roll = Noise.Hash(10, at, 0);
        var flip = (roll & 2) == 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
        // A little light and shade between neighbours, so a wood reads as trees and not a hedge.
        ink = Dim(ink, 0.84f + 0.16f * ((roll >> 3 & 7) / 7f));
        var where = new Vector2(x * U + U / 2 - Sheet.CrownWide / 2 - view.Corner.X, top * U + 10 - Sheet.CrownTall - view.Corner.Y + (column.TreeKind == 3 ? 14 : 6));
        batch.Draw(sheet.Texture, where, Sheet.Crown(column.TreeKind, roll), ink, 0, Vector2.Zero, 1, flip, 0);
    }

    /// <summary>A thread of light up from the ground wherever claimed land begins, gold for your own and red for anyone else's.</summary>
    private void DrawBorder(Journey journey, ClaimBook claims, View view, int x, double time)
    {
        var id = journey.Curtain.At(x);
        if (claims.At(id, x) is not { } claim) return;
        var off = Land.Between(claim.X, x);
        if (off != -claim.West && off != claim.East) return;
        var ink = claim.Holder == journey.Name ? new Color(255, 214, 120) : new Color(255, 120, 104);
        var (px, ground) = (x * U - view.Corner.X + (off < 0 ? 0 : U - 1), journey.ColumnAt(x).Surface * U - view.Corner.Y);
        batch.Draw(sheet.Texture, new Rectangle(px, ground - 72, 1, 72), Sheet.Fade, ink * 0.7f);
        for (var n = 0; n < 4; n++)
        {
            var rise = (float)((time * 0.22 + n * 0.25) % 1);
            batch.Draw(sheet.Texture, new Rectangle(px - 1 + n % 3, ground - (int)(rise * 80), 1, 2), Sheet.White, ink * (0.9f * (1 - rise)));
        }
    }

    private void DrawStranger(Stranger who, float clarity, View view, Body self, double time)
    {
        // Same place, different dimension: draw them where they are on the turn of the ring nearest to you.
        var x = who.X + Land.Width * Math.Round((self.X - who.X) / Land.Width);
        var frame = Math.Abs(Math.Sin(time * 1.1 + who.Name.Length)) > 0.15 ? 1 + (int)(who.X * 1.4 % 4 + 4) % 4 : 0;
        DrawFigure(view, x, who.Feet, who.Facing, frame, CloakOf(who.Name), clarity);
    }

    /// <summary>A pale outline of light over anyone in another dimension, so the faintest can still be found.</summary>
    private void DrawAura(Stranger who, float clarity, View view, double time)
    {
        if (clarity >= 1) return;
        var (x, y) = ((int)(who.X * U) - view.Corner.X, (int)(who.Feet * U) - view.Corner.Y);
        for (var n = 0; n < 5; n++)
        {
            var rise = (float)((time * 0.35 + n * 0.21) % 1);
            var drift = (int)(MathF.Sin((float)time + n * 2.1f) * 5);
            batch.Draw(sheet.Texture, new Rectangle(x + drift, y - (int)(rise * 26), 1, 1), Sheet.White, new Color(190, 214, 255) * (clarity * (1 - rise)));
        }
    }

    private void DrawFigure(View view, double x, double feet, int facing, int frame, Color cloak, float alpha)
    {
        var where = new Vector2((int)Math.Floor(x * U) - Sheet.FigureWide / 2 - view.Corner.X, (int)Math.Round(feet * U) - Sheet.FigureTall - view.Corner.Y);
        var flip = facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        batch.Draw(sheet.Texture, where, Sheet.Figure(frame, false), Color.White * alpha, 0, Vector2.Zero, 1, flip, 0);
        batch.Draw(sheet.Texture, where, Sheet.Figure(frame, true), cloak * alpha, 0, Vector2.Zero, 1, flip, 0);
    }

    private void DrawAim(View view, Spot spot, Journey journey)
    {
        var (x, y) = (spot.X * U - view.Corner.X, spot.Row * U - view.Corner.Y);
        var ink = (journey.CanDig(spot) ? Color.White : new Color(200, 200, 210) * 0.45f) * 0.8f;
        batch.Draw(sheet.Texture, new Rectangle(x, y, U, 1), Sheet.White, ink);
        batch.Draw(sheet.Texture, new Rectangle(x, y + U - 1, U, 1), Sheet.White, ink);
        batch.Draw(sheet.Texture, new Rectangle(x, y + 1, 1, U - 2), Sheet.White, ink);
        batch.Draw(sheet.Texture, new Rectangle(x + U - 1, y + 1, 1, U - 2), Sheet.White, ink);
    }

    private static int FrameOf(Body body) =>
        !body.Grounded ? 5 : Math.Abs(body.SpeedX) < 0.5 ? 0 : 1 + (int)((body.X * 0.9 % 4 + 4) % 4);

    private static Color CloakOf(string name)
    {
        var hue = Noise.Unit(77, name.Length, name[0]) * MathF.Tau;
        return new Color(0.62f + 0.3f * MathF.Cos(hue), 0.62f + 0.3f * MathF.Cos(hue - 2.1f), 0.62f + 0.3f * MathF.Cos(hue + 2.1f));
    }

    private void Put(View view, Rectangle from, int x, int row, Color ink) =>
        batch.Draw(sheet.Texture, new Vector2(x * U - view.Corner.X, row * U - view.Corner.Y), from, ink);

    private static Color Dim(Color c, float by) => new((int)(c.R * by), (int)(c.G * by), (int)(c.B * by), c.A);
}
