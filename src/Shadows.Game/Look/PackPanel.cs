using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Hands;

namespace Shadows.Game.Look;

/// <summary>Everything you carry, what it is for and what it weighs. Choosing a thing puts it down.</summary>
internal sealed class PackPanel(SpriteBatch batch, Sheet sheet, Pen pen) : IPanel
{
    private const int Top = 66, First = Top + 8 + PackRows.Head, Line = 15;

    private readonly PackRows _rows = new(batch, sheet, pen, shown: 6);
    private int _chosen;

    public bool IsOpen { get; private set; }

    public void Open(Journey journey) => IsOpen = true;

    public void Close() => IsOpen = false;

    /// <summary>What was asked to be put down just now, if anything was.</summary>
    public (Item Item, int Count)? Step(Input input, View view, Journey journey)
    {
        _rows.Settle(journey.Pack);
        var all = Things(view, journey);
        if (all.Count == 0) return null;
        _chosen = Math.Clamp(_chosen, 0, all.Count - 1);
        var under = all.FindIndex(t => _rows.IsShown(t.Place, First) && t.Place.Contains(view.PixelAt(input.Mouse)));
        if (input.MouseMoved && under >= 0) _chosen = under;

        var way = Grid.Arrows(input);
        if (way != default)
        {
            _chosen = all.IndexOf(Grid.Toward(all, all[_chosen], t => t.Place, way));
            _rows.Reveal(all[_chosen].Place, First);
            return null;
        }
        if (input.RightClicked && under >= 0) return (all[under].Item, 1);
        if (!input.Tapped(Keys.Enter) && !(input.LeftClicked && under >= 0)) return null;
        var (item, count, _) = all[input.LeftClicked && under >= 0 ? under : _chosen];
        return (item, input.Down(Keys.LeftShift, Keys.RightShift) ? count : Math.Min(count, Chest.Pile));
    }

    public void Draw(Journey journey, View view, in Palette p)
    {
        var left = Left(view);
        var foot = First + _rows.Tall(journey.Pack) + 4;
        pen.Box(left, Top, PackRows.Wide, foot + 3 * Line + 5 - Top, Pen.Panel * 0.92f);
        pen.Box(left, Top, PackRows.Wide, 1, Pen.Lit * 0.6f);
        left += PackRows.Edge;
        _rows.DrawHead(journey, left, First);
        var all = Things(view, journey);
        for (var n = 0; n < all.Count; n++)
            if (_rows.IsShown(all[n].Place, First)) _rows.DrawThing(journey.Character, all[n].Item, all[n].Count, all[n].Place, n == _chosen, p);
        if (_chosen < all.Count)
        {
            var (item, count, _) = all[_chosen];
            var name = Words.Some(item, count);
            pen.Text(name, left, foot, Pen.Lit);
            pen.Text(Words.Effect(item), left + pen.Width(name) + 10, foot, Pen.Quiet);
            var weight = Words.Heft(item, count);
            pen.Text(weight, left, foot + Line, Pen.Quiet);
            if (Grades.ToUse(item) is var (kind, least)) pen.Text(Words.ToUse(kind, least), left + pen.Width(weight) + 14, foot + Line, journey.Character.CanUse(item) ? Pen.Good : Pen.Bad);
            pen.Text("Click or Enter: put down a pile. Right click: one. Shift: all", left, foot + 2 * Line, Pen.Quiet);
        }
        else pen.Text("There is a limit to what anyone can carry. Strength raises it.", left, foot + 2 * Line, Pen.Quiet);
    }

    private static int Left(View view) => (view.Size.X - PackRows.Wide) / 2;

    private List<(Item Item, int Count, Rectangle Place)> Things(View view, Journey journey) => [.. _rows.Things(journey.Pack, Left(view) + PackRows.Edge, First)];
}
