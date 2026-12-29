using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Generation;
using Shadows.Core.Play;

namespace Shadows.Game.Look;

/// <summary>The end of a round of the darkness, over whatever there is to see of the world: what it does to the light, and then a few words. It goes again by itself.</summary>
internal sealed class Finale(SpriteBatch batch, Sheet sheet, Pen pen)
{
    /// <summary>Seconds of only looking, over which the words come and go, and until all of it is gone.</summary>
    private const double Looking = 1.6, Coming = 0.8, Whole = 12;

    /// <summary>There is nothing left of it to draw.</summary>
    public static bool IsDone(double since) => since > Whole;

    /// <param name="since">Seconds since the round ended.</param>
    public void Draw(View view, Rounds rounds, double since)
    {
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        var (wide, tall, isBeaten, fade) = (view.Size.X, view.Size.Y, rounds.Last == Outcome.Beaten, (float)Math.Clamp((Whole - since) / 2, 0, 1));
        if (isBeaten)
        {
            // All the light it ever swallowed, at once, and then morning.
            var flash = (float)(since < 0.25 ? since / 0.25 : Math.Max(0, 1 - (since - 0.25) / 3.2));
            pen.Box(0, 0, wide, tall, new Color(255, 250, 232) * (flash * flash));
            for (var n = 0; n < 60; n++)
            {
                var (rise, x) = ((float)((since * (0.05 + 0.06 * Noise.Unit(71, n, 0)) + Noise.Unit(71, n, 1)) % 1), Noise.Unit(71, n, 2) * wide);
                pen.Box((int)(x + MathF.Sin((float)since + n) * 6), (int)(tall * (1 - rise)), 1, 2, new Color(255, 232, 160) * (0.75f * fade * MathF.Sin(rise * MathF.PI) * (float)Math.Clamp(since - 1, 0, 1)));
            }
        }
        else
        {
            // It comes in from every side, and when it goes it leaves the world to be seen.
            var closing = (float)Math.Clamp(since / Looking, 0, 1) * fade;
            batch.Draw(sheet.Texture, new Rectangle(0, (int)(-tall * (1 - closing)), wide, tall), Sheet.White, new Color(5, 1, 10) * (0.8f * closing));
            for (var n = 0; n < 26; n++)
            {
                var (x, high) = ((int)(Noise.Unit(72, n, 0) * wide), (int)(tall * closing * (0.3f + 0.7f * Noise.Unit(72, n, 1))));
                batch.Draw(sheet.Texture, new Rectangle(x, tall - high, 5 + n % 9, high), Sheet.Fade, new Color(5, 1, 10) * (0.9f * fade));
                if ((Noise.Hash(73, (int)(since * 9), n) & 15) == 0) pen.Box(x + 2, tall - high, 1, high, new Color(80, 255, 96) * (0.5f * closing));
            }
        }
        if (since > Looking) DrawWords(view, rounds, Math.Min(fade, (float)Math.Clamp((since - Looking) / Coming, 0, 1)), isBeaten ? Pen.Lit : new Color(196, 150, 255));
        batch.End();
    }

    private void DrawWords(View view, Rounds rounds, float share, Color ink)
    {
        const int line = 17, top = 34;
        var (title, more) = Words.Of(rounds);
        var (middle, lines) = (view.Size.X / 2, pen.Wrap(more, 460).ToArray());
        var tall = 66 + lines.Length * line;
        pen.Box(0, top, view.Size.X, tall, Pen.Panel * (0.86f * share));
        pen.Box(0, top, view.Size.X, 1, ink * share);
        pen.Box(0, top + tall - 1, view.Size.X, 1, ink * share);
        pen.Centred(title, middle, top + 12, ink * share, Pen.Plain * 2);
        for (var n = 0; n < lines.Length; n++) pen.Centred(lines[n], middle, top + 52 + n * line, Pen.Ink * share);
    }
}
