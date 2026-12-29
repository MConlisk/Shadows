using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Generation;

namespace Shadows.Game.Look;

/// <summary>
/// The sky, and the far hills and woods under it. Every column has the colours of its own dimension, so that shadow is to be
/// seen in the sky as well. Nothing in it is anywhere: whatever is further off goes past more slowly.
/// </summary>
internal sealed class Sky(SpriteBatch batch, Sheet sheet, Art art)
{
    private const int U = Sheet.Unit;
    /// <summary>Row of the ground that everything far off stands on.</summary>
    private const int Horizon = 384;

    /// <summary>One line of hills or of trees.</summary>
    /// <param name="Follow">How much of the way it goes along with the land, 0 to 1.</param>
    /// <param name="Lift">How far its top is over the horizon, in units.</param>
    /// <param name="Fade">How much of the sky's colour is between.</param>
    /// <param name="Foot">How light the bottom of the picture is, for what goes on under it.</param>
    private readonly record struct Far(int Picture, float Follow, int Lift, float Fade, bool IsWood, float Foot = 1);

    private static readonly Far[] Lines = [new(0, 0.05f, 118, 0.8f, false), new(1, 0.11f, 78, 0.6f, true), new(2, 0.19f, 66, 0.4f, true), new(3, 0.3f, 44, 0.2f, true, 0.8f)];

    /// <param name="soft">The colours of every column in view, eased from each dimension's to the next.</param>
    /// <param name="left">The first of those columns.</param>
    public void Draw(View view, Palette[] soft, int left, double time)
    {
        var (w, h, from) = (view.Size.X, view.Size.Y, view.From);
        // The horizon stays with the ground and not the screen, so climbing shows more sky.
        var horizon = (int)Math.Clamp(Horizon * U - from.Y, 0, h * 3);
        for (var n = 0; n < soft.Length; n++)
        {
            var x = (left + n) * U - view.Corner.X;
            Box(x, 0, U, h, soft[n].SkyTop);
            batch.Draw(sheet.Texture, new Rectangle(x, horizon - h, U, h), Sheet.Fade, soft[n].SkyLow);
            if (horizon < h) Box(x, horizon, U, h - horizon, soft[n].SkyLow);
        }

        for (var n = 0; n < 110; n++)
        {
            var (x, y) = (MathF.Floor(Noise.Unit(3, n, 0) * w * 2) / 2, MathF.Floor(Noise.Unit(3, n, 1) * h * 1.4f) / 2);
            var glow = At(x).Stars * (0.45f + 0.4f * MathF.Sin((float)time * (0.6f + Noise.Unit(3, n, 2)) + n));
            if (glow > 0) batch.Draw(sheet.Texture, new Vector2(x, y), Sheet.White, Color.White * glow, 0, Vector2.Zero, n % 7 == 0 ? 0.5f : 0.25f, SpriteEffects.None, 0);
        }

        var mid = At(w / 2f);
        var sun = new Vector2(w * 7 / 10, Math.Clamp(horizon - 168, 20, h));
        var shine = Color.Lerp(new Color(255, 240, 200), new Color(222, 228, 246), mid.Stars);
        for (var ring = 3; ring > 0; ring--) batch.Draw(sheet.Texture, new Rectangle((int)sun.X + 8 - 7 * ring - 6, (int)sun.Y + 8 - 7 * ring - 6, 14 * ring + 12, 14 * ring + 12), Sheet.Disc, shine * (0.07f * (1 - mid.HazeDepth)));
        Piece("sun", sun, shine * (0.95f - 0.6f * mid.HazeDepth));

        DrawClouds();
        DrawFlocks();
        foreach (var line in Lines) DrawFar(line);

        Palette At(float x) => soft[Math.Clamp((int)Math.Floor((x + view.Corner.X) / U) - left, 0, soft.Length - 1)];

        void DrawClouds()
        {
            // They come round again after somewhat more than the width of the picture.
            var around = Math.Max(w, 480) + 200;
            for (var n = 0; n < 11; n++)
            {
                var near = 0.35f + 0.65f * Noise.Unit(31, n, 0);
                var x = Around(Noise.Unit(31, n, 1) * around + (float)time * (0.6f + 1.8f * near) - from.X * 0.045f * near, around) - 100;
                var y = 8 + Noise.Unit(31, n, 2) * h * 0.42f - (h - horizon) * 0.12f;
                var p = At(x + 40);
                var ink = Color.Lerp(Color.White, p.SkyLow, 0.35f + 0.3f * (1 - near)).ToVector3() * p.Daylight.ToVector3();
                Piece($"cloud/{(n * 5 + 3) % 6}", new Vector2(x, y), new Color(ink) * (0.92f * (1 - 0.7f * p.HazeDepth) * (1 - 0.75f * p.Stars)));
            }
        }

        // They only fly by day.
        void DrawFlocks()
        {
            for (var n = 0; n < 3; n++)
            {
                var x = Around(Noise.Unit(32, n, 0) * 1400 + (float)time * (5 + 2 * n) - from.X * 0.06f, w + 700) - 40;
                var p = At(x);
                Piece($"flock/{n}", new Vector2(x, 26 + n * 21 + MathF.Sin((float)time * 0.4f + n) * 4), Color.Lerp(p.DeepRock, p.SkyLow, 0.35f) * (0.85f * (1 - p.Stars) * (1 - p.HazeDepth)));
            }
        }

        void DrawFar(in Far line)
        {
            var picture = art[$"far/{line.Picture}"];
            // In whole pixels, or it would shimmer as it goes.
            var gone = (int)Math.Floor(from.X * line.Follow * View.Fine);
            var top = horizon - (int)((horizon - h * 0.62f) * (1 - line.Follow) * 0.6f) - line.Lift;
            var tall = picture.Height / View.Fine;
            // All of the line first, and then the foot of it: going from one picture to another and back is what takes a computer time.
            for (var x = 0; x < w; x += Strip)
            {
                if (InkOf(line, At(x)) is not { A: > 0 } ink) continue;
                var into = ((x * View.Fine + gone) % picture.Width + picture.Width) % picture.Width;
                // Some of it from its other end where it comes round.
                var first = Math.Min(Strip * View.Fine, picture.Width - into);
                batch.Draw(art.Texture, new Vector2(x, top), new Rectangle(picture.X + into, picture.Y, first, picture.Height), ink, 0, Vector2.Zero, Art.Scale, SpriteEffects.None, 0);
                if (first < Strip * View.Fine) batch.Draw(art.Texture, new Vector2(x + first * Art.Scale, top), new Rectangle(picture.X, picture.Y, Strip * View.Fine - first, picture.Height), ink, 0, Vector2.Zero, Art.Scale, SpriteEffects.None, 0);
            }
            if (top + tall >= h) return;
            for (var x = 0; x < w; x += Strip)
            {
                if (InkOf(line, At(x)) is not { A: > 0 } ink) continue;
                // The land they stand on comes up into them by degrees, or there would be a line along the foot of them.
                var foot = new Color(ink.ToVector3() * line.Foot) * (ink.A / 255f);
                batch.Draw(sheet.Texture, new Rectangle(x, top + tall - Rise, Strip, Rise), Sheet.Fade, foot);
                Box(x, top + tall, Strip, h - top - tall, foot);
            }
        }

        static Color InkOf(in Far line, in Palette p)
        {
            var ink = Color.Lerp(Color.Lerp(p.DeepRock, p.Grass, line.IsWood ? 0.62f : 0.25f), Color.Lerp(p.SkyLow, p.SkyTop, 0.42f), line.Fade + (1 - line.Fade) * p.HazeDepth * 0.7f);
            // As light as the day is, but never so dark that the shape of it is lost.
            ink = new Color(ink.ToVector3() * Vector3.Lerp(p.Daylight.ToVector3(), Vector3.One, 0.12f * line.Fade));
            return line.IsWood ? ink * p.Woods : ink;
        }

        void Piece(string name, Vector2 where, Color ink) => batch.Draw(art.Texture, new Vector2(MathF.Floor(where.X * 2) / 2, MathF.Floor(where.Y * 2) / 2), art[name], ink, 0, Vector2.Zero, Art.Scale, SpriteEffects.None, 0);
    }

    /// <summary>Units across that are drawn with one colour.</summary>
    private const int Strip = 4;

    /// <summary>Units over the foot of a line of hills or woods that the land goes up into it.</summary>
    private const int Rise = 34;

    private void Box(int x, int y, int wide, int tall, Color ink) => batch.Draw(sheet.Texture, new Rectangle(x, y, wide, tall), Sheet.White, ink);

    private static float Around(float at, float all) => (at % all + all) % all;
}
