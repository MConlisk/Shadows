using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Generation;
using Shadows.Core.Play;

namespace Shadows.Game.Look;

/// <summary>The end of a world: a few moments of looking at what became of it, and then a few words about it.</summary>
internal sealed class Finale(SpriteBatch batch, Sheet sheet, Pen pen)
{
    /// <summary>Seconds of only looking, and over which the words come after that.</summary>
    private const double Looking = 5, Coming = 1.2;

    /// <summary>The words are there, so that there is something to say yes to.</summary>
    public static bool IsSaid(double since) => since > Looking + Coming / 2;

    /// <param name="since">Seconds since it ended.</param>
    /// <param name="notes">What else there is to say of it, a line each.</param>
    public void Draw(View view, Ending ending, double since, IReadOnlyList<string> notes)
    {
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        var (wide, tall, hasWon) = (view.Size.X, view.Size.Y, ending.How == Outcome.Won);
        if (hasWon)
        {
            // All the light it ever swallowed, at once, and then morning.
            var flash = (float)(since < 0.25 ? since / 0.25 : Math.Max(0, 1 - (since - 0.25) / 3.2));
            pen.Box(0, 0, wide, tall, new Color(255, 250, 232) * (flash * flash));
            for (var n = 0; n < 60; n++)
            {
                var (rise, x) = ((float)((since * (0.05 + 0.06 * Noise.Unit(71, n, 0)) + Noise.Unit(71, n, 1)) % 1), Noise.Unit(71, n, 2) * wide);
                pen.Box((int)(x + MathF.Sin((float)since + n) * 6), (int)(tall * (1 - rise)), 1, 2, new Color(255, 232, 160) * (0.75f * MathF.Sin(rise * MathF.PI) * (float)Math.Clamp(since - 1, 0, 1)));
            }
        }
        else
        {
            // It comes in from every side.
            var closing = (float)Math.Clamp(since / Looking, 0, 1);
            batch.Draw(sheet.Texture, new Rectangle(0, (int)(-tall * (1 - closing)), wide, tall), Sheet.White, new Color(5, 1, 10) * (0.8f * closing));
            for (var n = 0; n < 26; n++)
            {
                var (x, high) = ((int)(Noise.Unit(72, n, 0) * wide), (int)(tall * closing * (0.3f + 0.7f * Noise.Unit(72, n, 1))));
                batch.Draw(sheet.Texture, new Rectangle(x, tall - high, 5 + n % 9, high), Sheet.Fade, new Color(5, 1, 10) * 0.9f);
                if ((Noise.Hash(73, (int)(since * 9), n) & 15) == 0) pen.Box(x + 2, tall - high, 1, high, new Color(80, 255, 96) * (0.5f * closing));
            }
        }
        if (since > Looking) DrawWords(view, ending, (float)Math.Clamp((since - Looking) / Coming, 0, 1), notes, hasWon);
        batch.End();
    }

    private void DrawWords(View view, Ending ending, float share, IReadOnlyList<string> notes, bool hasWon)
    {
        const int line = 17;
        var (title, more) = Words.Of(ending);
        var middle = view.Size.X / 2;
        var lines = pen.Wrap(more, 430).ToArray();
        var tall = 74 + lines.Length * line + notes.Count * line + 40;
        var top = (view.Size.Y - tall) / 2;
        pen.Box(0, top, view.Size.X, tall, Pen.Panel * (0.86f * share));
        pen.Box(0, top, view.Size.X, 1, (hasWon ? Pen.Lit : new Color(150, 96, 255)) * share);
        pen.Box(0, top + tall - 1, view.Size.X, 1, (hasWon ? Pen.Lit : new Color(150, 96, 255)) * share);
        pen.Centred(title, middle, top + 14, (hasWon ? Pen.Lit : new Color(196, 150, 255)) * share, Pen.Plain * 2);
        var y = top + 54;
        foreach (var words in lines) Say(words, Pen.Ink);
        y += 8;
        foreach (var words in notes) Say(words, Pen.Quiet);
        pen.Centred("Enter  back to the title", middle, top + tall - 24, Pen.Lit * share);

        void Say(string words, Color ink)
        {
            pen.Centred(words, middle, y, ink * share);
            y += line;
        }
    }
}
