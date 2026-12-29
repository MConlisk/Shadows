using Microsoft.Xna.Framework;
using Shadows.Core.Generation;

namespace Shadows.Game.Look;

/// <summary>
/// What the corruption makes of anything alive that it gets into. Whatever it was, it goes black, with a violet edge to it and
/// green lightning in the cracks, and black thorns grow out of it. So nobody has to look twice to know one from the other sort,
/// by its outline alone if there is no more of it to see.
/// </summary>
internal static class Taint
{
    public static readonly Color Lightning = new(96, 255, 110), Edge = new(126, 58, 204);
    private static readonly Color Blackest = new(12, 5, 20), Palest = new(58, 30, 84);

    /// <summary>A thorn. It starts somewhere inside and grows out from wherever that way leaves the picture.</summary>
    internal readonly record struct Thorn(int X, int Y, float ToX, float ToY, int Long);

    /// <summary>What a picture becomes, and all of it that shines, which is there to be seen however dark it is.</summary>
    /// <param name="ink">One picture, with room round it for the thorns.</param>
    /// <param name="which">Another of these cracks in other places.</param>
    /// <param name="eye">The square of its eyes.</param>
    public static (Color[] Black, Color[] Shine) Of(Color[] ink, int wide, uint which, int cracks, ReadOnlySpan<Thorn> thorns, Rectangle eye)
    {
        var tall = ink.Length / wide;
        var (black, shine) = (new Color[ink.Length], new Color[ink.Length]);
        foreach (var thorn in thorns)
        {
            var (x, y, grown) = ((float)thorn.X, (float)thorn.Y, 0);
            while (Has((int)MathF.Round(x), (int)MathF.Round(y))) (x, y) = (x + thorn.ToX, y + thorn.ToY);
            for (; grown < thorn.Long; grown++, x += thorn.ToX, y += thorn.ToY)
            {
                if (At((int)MathF.Round(x), (int)MathF.Round(y)) is not (>= 0 and var n)) break;
                var isTip = grown >= thorn.Long - 2;
                (black[n], shine[n]) = (isTip ? Edge : Blackest, isTip ? Edge * 0.6f : default);
            }
        }
        for (var y = 0; y < tall; y++)
            for (var x = 0; x < wide; x++)
            {
                if (!Has(x, y)) continue;
                var (n, c) = (y * wide + x, ink[y * wide + x]);
                // Whatever gave light still does, and now it is this sort.
                if (c.R == 255 && c.G > 200) (black[n], shine[n]) = (Lightning, Lightning * 0.9f);
                else if (!Has(x - 1, y) || !Has(x + 1, y) || !Has(x, y - 1)) (black[n], shine[n]) = (Edge, Edge * 0.42f);
                else black[n] = Color.Lerp(Blackest, Palest, (c.R * 0.3f + c.G * 0.59f + c.B * 0.11f) / 255);
            }
        // The cracks are always in the same places, however whatever they are in moves, so that they don't flicker.
        for (var crack = 0; crack < cracks; crack++)
        {
            var (x, y) = (wide / 4 + (int)(Roll(crack, 0) * wide / 2), tall / 4 + (int)((crack + Roll(crack, 1)) / cracks * tall * 0.6f));
            var side = Roll(crack, 2) < 0.5f ? -1 : 1;
            for (var step = 1; step < wide / 2; step++)
            {
                if (Has(x, y) && Has(x, y - 1)) (black[y * wide + x], shine[y * wide + x]) = (Lightning, Lightning * (0.65f + 0.35f * Roll(crack, 40 + step)));
                if (Roll(crack, 2 + step) is var turn && turn < 0.62f) x += side;
                if (turn > 0.38f) y++;
            }
        }
        for (var y = eye.Top; y < eye.Bottom; y++) for (var x = eye.Left; x < eye.Right; x++) if (At(x, y) is >= 0 and var n) black[n] = shine[n] = Color.Lerp(Lightning, Color.White, 0.35f);
        return (black, shine);

        bool Has(int x, int y) => At(x, y) is >= 0 and var n && ink[n].A > 90;
        int At(int x, int y) => x >= 0 && x < wide && y >= 0 && y < tall ? y * wide + x : -1;
        float Roll(int crack, int step) => Noise.Unit(0x7A1, (int)which, crack, step);
    }
}
