using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Shadows.Game.Hands;

namespace Shadows.Game.Look;

/// <summary>Things laid out in cells, to be chosen with the mouse or the arrow keys.</summary>
internal static class Grid
{
    public const int Cell = 22;

    private static readonly Color Dull = new(196, 180, 176), Inside = new(18, 14, 18);

    /// <summary>Which way the arrow keys were just pressed.</summary>
    public static (int Across, int Down) Arrows(Input input) =>
        ((input.Tapped(Keys.Right) ? 1 : 0) - (input.Tapped(Keys.Left) ? 1 : 0), (input.Tapped(Keys.Down) ? 1 : 0) - (input.Tapped(Keys.Up) ? 1 : 0));

    /// <summary>The nearest cell that way, or the same one if there is none.</summary>
    public static T Toward<T>(IReadOnlyList<T> cells, T from, Func<T, Rectangle> placeOf, (int Across, int Down) way)
    {
        var at = placeOf(from);
        var ahead = cells.Where(c => placeOf(c) is var p && (way.Across != 0 ? Math.Sign(p.X - at.X) == way.Across && p.Y == at.Y : Math.Sign(p.Y - at.Y) == way.Down)).ToArray();
        return ahead.Length == 0 ? from : ahead.MinBy(c => Math.Abs(placeOf(c).X - at.X) + 8 * Math.Abs(placeOf(c).Y - at.Y))!;
    }

    public static Rectangle Place(int left, int top, int column, int row) => new(left + column * Cell, top + row * Cell, Cell - 2, Cell - 2);

    public static void DrawCell(Pen pen, Rectangle place, Color? rim = null)
    {
        pen.Cell(place, Dull);
        pen.Box(place.X + 2, place.Y + 2, place.Width - 4, place.Height - 4, Inside * 0.45f);
        if (rim is { } ink) DrawRim(pen, place, ink);
    }

    /// <summary>A line round something chosen.</summary>
    public static void DrawRim(Pen pen, Rectangle place, Color ink)
    {
        pen.Box(place.X + 1, place.Y, place.Width - 2, 1, ink);
        pen.Box(place.X + 1, place.Bottom - 1, place.Width - 2, 1, ink);
        pen.Box(place.X, place.Y + 1, 1, place.Height - 2, ink);
        pen.Box(place.Right - 1, place.Y + 1, 1, place.Height - 2, ink);
    }

    /// <summary>The number that reaches a place on the belt, faint in the corner of it.</summary>
    public static void DrawKey(Pen pen, Rectangle place, int across) => pen.Text($"{(across + 1) % 10}", place.X + 2, place.Y - 1, Pen.Quiet * 0.8f, Pen.Small);

    /// <summary>How many there are, in the corner of a cell. It has a dark plate behind it, or it is lost on anything bright.</summary>
    public static void DrawCount(Pen pen, Rectangle place, int count)
    {
        var wide = pen.Width($"{count}", Pen.Small);
        pen.Box(place.Right - 3 - wide, place.Bottom - 9, wide + 2, 8, Inside * 0.75f);
        pen.Text($"{count}", place.Right - 2 - wide, place.Bottom - 11, Pen.Ink, Pen.Small);
    }
}
