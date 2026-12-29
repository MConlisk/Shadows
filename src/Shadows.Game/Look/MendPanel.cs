using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Hands;

namespace Shadows.Game.Look;

/// <summary>Everything on somebody's land that the darkness has worn down, and what it takes to have it back as it was built.</summary>
internal sealed class MendPanel(SpriteBatch batch, Sheet sheet, Pen pen) : IPanel
{
    private const int Wide = 520, Edge = 12, Line = 15, RowTall = 22, Top = 66, Head = 46, Shown = 8;

    private IReadOnlyList<Mend> _worn = [];
    private int _page;

    public bool IsOpen { get; private set; }

    public void Open(Journey journey) => (IsOpen, _page) = (true, 0);

    public void Close() => IsOpen = false;

    /// <summary>Takes in what there is to mend.</summary>
    public void Know(IReadOnlyList<Mend> worn) => _worn = worn;

    private int Pages => Math.Max(1, (_worn.Count + Shown - 1) / Shown);

    private Mend[] OnPage => [.. _worn.Skip(_page * Shown).Take(Shown)];

    /// <summary>What they would like to have mended just now.</summary>
    public Mend? Step(Input input, View view)
    {
        if (input.Tapped(Keys.D9)) _page++;
        _page %= Pages;
        var (mouse, here) = (view.PixelAt(input.Mouse), OnPage);
        for (var n = 0; n < here.Length; n++) if (input.Tapped(Keys.D1 + n) || (input.LeftClicked && Place(view, n).Contains(mouse))) return here[n];
        return null;
    }

    public void Draw(Journey journey, View view, in Palette p)
    {
        var (left, here) = (Left(view), OnPage);
        var tall = Head + Math.Max(1, here.Length) * RowTall + 26;
        pen.Box(left, Top, Wide, tall, Pen.Panel * 0.92f);
        pen.Box(left, Top, Wide, 1, Pen.Lit * 0.6f);
        pen.Text("What the darkness has worn", left + Edge, Top + 5, Pen.Lit);
        if (Pages > 1) pen.Text("9  more", left + Wide - Edge - pen.Width("9  more"), Top + 5, Pen.Quiet);
        pen.Text($"You carry {journey.Has(Tile.Wood)} wood and {journey.Has(Tile.Stone)} stone. What is in the chests on this land will do as well.", left + Edge, Top + 5 + Line, Pen.Quiet);
        if (here.Length == 0) pen.Text("Nothing on this land wants mending.", left + Edge, Top + Head + 3, Pen.Ink);
        for (var n = 0; n < here.Length; n++) DrawRow(journey, Place(view, n), here[n], n, p);
        pen.Text(here.Length > 0 ? "Pick one, and it is as you built it again.   B  close" : "B  close", left + Edge, Top + tall - 20, Pen.Quiet);
    }

    private void DrawRow(Journey journey, Rectangle place, Mend mend, int n, in Palette p)
    {
        pen.Box(place.X, place.Y, place.Width, place.Height - 2, Pen.Lit * 0.07f);
        pen.Text($"{n + 1}", place.X + 6, place.Y + 2, Pen.Lit);
        pen.Text(Words.Of(mend), place.X + 24, place.Y + 2, Pen.Ink);
        pen.Text(Words.Off(Land.Between(journey.Body.X, mend.At.X)), place.X + 226, place.Y + 2, Pen.Quiet);
        var x = place.Right - 6;
        foreach (var (item, count) in mend.Needs.Reverse())
        {
            var has = journey.Has(item) >= count;
            pen.Text($"{count}", x -= pen.Width($"{count}"), place.Y + 2, has ? Pen.Good : Pen.Ink);
            Icons.Draw(batch, sheet, item, x -= Icons.Size + 4, place.Y + 2, p);
            x -= 14;
        }
    }

    private static int Left(View view) => (view.Size.X - Wide) / 2;

    private static Rectangle Place(View view, int n) => new(Left(view) + Edge - 4, Top + Head + n * RowTall, Wide - 2 * Edge + 8, RowTall);
}
