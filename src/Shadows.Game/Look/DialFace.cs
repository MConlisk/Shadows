using Microsoft.Xna.Framework;
using Shadows.Core.Dimensions;

namespace Shadows.Game.Look;

/// <summary>One dial of the lock: a ring of sixteen ticks, the town's at the top and the darkness's at the bottom, and a mark that goes round them.</summary>
internal static class DialFace
{
    /// <summary>From the middle to the edge.</summary>
    public const int Radius = 12;
    private const int Rim = 10;

    private static readonly Color Face = new(26, 26, 40), Dull = new(70, 72, 92), Tick = new(104, 106, 128), Dark = new(176, 74, 118);
    /// <summary>How far the ring reaches to either side, row by row from its middle.</summary>
    private static readonly int[] Outer = Spans(Radius + 0.4), Inner = Spans(Radius - 0.7);

    /// <param name="at">Where the mark is, in clicks clockwise from the top. It can be between two of them.</param>
    public static void Draw(Pen pen, int middle, int y, double at, bool isChosen)
    {
        Fill(Outer, isChosen ? Pen.Lit : Dull);
        Fill(Inner, Face);
        for (var n = 0; n < DimensionId.Notches; n++)
        {
            var (x, down) = On(n);
            var isEnd = n % DimensionId.HalfWay == 0;
            pen.Box(middle + x - (isEnd ? 1 : 0), y + down, isEnd ? 3 : 1, isEnd ? 2 : 1, n == 0 ? Pen.Lit * 0.8f : isEnd ? Dark : Tick);
        }
        var (markX, markY) = On(at);
        pen.Box(middle + markX - 2, y + markY - 2, 5, 5, Face);
        pen.Box(middle + markX - 1, y + markY - 1, 3, 3, isChosen ? Pen.Lit : Pen.Ink);

        void Fill(int[] spans, Color ink)
        {
            for (var row = 0; row < spans.Length; row++)
                foreach (var side in row == 0 ? new[] { 0 } : [row, -row]) pen.Box(middle - spans[row], y + side, 2 * spans[row] + 1, 1, ink);
        }
    }

    private static (int X, int Y) On(double at) => Math.SinCos(at * Math.Tau / DimensionId.Notches) is var (sin, cos) ? ((int)Math.Round(sin * Rim), (int)Math.Round(-cos * Rim)) : default;

    private static int[] Spans(double radius) => [.. Enumerable.Range(0, (int)radius + 1).Select(row => (int)Math.Sqrt(radius * radius - row * row))];
}
