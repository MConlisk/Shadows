using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Shadows.Core.Play;

namespace Shadows.Game.Look;

/// <summary>What you carry, laid out with a few rows of it in sight, and how near it is to all you can.</summary>
internal sealed class PackRows(SpriteBatch batch, Sheet sheet, Pen pen, int shown)
{
    public const int Across = 20, Edge = 12, Wide = Across * Grid.Cell - 2 + 2 * Edge;
    /// <summary>How far above the first row its heading stands.</summary>
    public const int Head = 18;

    private int _first;

    /// <summary>How tall it stands with this much to show.</summary>
    public int Tall(Pack pack) => Math.Clamp(RowsOf(pack), 1, shown) * Grid.Cell;

    /// <summary>With fewer things than before, there may be nothing left where it had been slid to.</summary>
    public void Settle(Pack pack) => _first = Math.Clamp(_first, 0, Math.Max(0, RowsOf(pack) - shown));

    /// <summary>Everything carried and where it is, in sight or not.</summary>
    public IEnumerable<(Item Item, int Count, Rectangle Place)> Things(Pack pack, int left, int top) =>
        pack.List.Select((held, n) => (held.Item, held.Count, Grid.Place(left, top, n % Across, n / Across - _first)));

    public bool IsShown(Rectangle place, int top) => place.Y >= top && RowOf(place, top) < shown;

    /// <summary>Slides to bring something into sight.</summary>
    public void Reveal(Rectangle place, int top) => _first += Math.Min(0, RowOf(place, top)) + Math.Max(0, RowOf(place, top) - shown + 1);

    public void DrawHead(Journey journey, int left, int top)
    {
        var (pack, most) = (journey.Pack, journey.Character.Carries);
        pen.Text("you carry", left, top - Head, Pen.Quiet);
        pen.Text(Words.Load(pack.Weight, most), left + pen.Width("you carry "), top - Head, pack.Weight >= most ? Pen.Bad : Pen.Ink);
        var right = left + Wide - 2 * Edge;
        if (pack.Counts.Count == 0) pen.Text("nothing", left, top + 2, Pen.Quiet);
        else if (RowsOf(pack) > shown) pen.Text("more: arrow keys", right - pen.Width("more: arrow keys"), top - Head, Pen.Quiet);
    }

    /// <summary>One thing in its cell. What you aren't able to use is dim.</summary>
    public void DrawThing(Character you, Item item, int count, Rectangle place, bool isChosen, in Palette p)
    {
        Grid.DrawCell(pen, place, isChosen ? Pen.Lit : null);
        Icons.Draw(batch, sheet, item, place.X + 2, place.Y + 2, p, you.CanUse(item) ? 1 : 0.4f);
        if (count > 1) Grid.DrawCount(pen, place, count);
    }

    private static int RowsOf(Pack pack) => (pack.Counts.Count + Across - 1) / Across;

    private static int RowOf(Rectangle place, int top) => (place.Y - top) / Grid.Cell;
}
