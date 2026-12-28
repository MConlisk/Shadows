using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Hands;

namespace Shadows.Game.Look;

/// <summary>What someone did with the things they carry: put so many of one down, or had their belt another way.</summary>
internal readonly record struct Sorting(Item Down, int Count, Belt? Belt);

/// <summary>
/// Everything you carry: the four rows you keep to hand, and beside them whatever has no place there. Things are picked up
/// and put where they are wanted, by dragging them or with one click and another.
/// </summary>
internal sealed class PackPanel(SpriteBatch batch, Sheet sheet, Pen pen) : IPanel
{
    private const int Top = 66, First = Top + 8 + PackRows.Head, Line = 15, Labels = 30, Gap = 6;
    private const int RestAcross = 8, RestDown = 5, Foot = First + RestDown * Grid.Cell + 4;

    /// <param name="Place">Its place on the belt, or null if it is with everything else.</param>
    private readonly record struct Cell(Item Item, int Count, int? Place, Rectangle At);

    private readonly PackRows _rows = new(batch, sheet, pen, shown: RestDown, across: RestAcross);
    private Belt _belt = Belt.Empty;
    private int _chosen = Belt.UsualRow * Belt.Across;
    /// <summary>What has been picked up, to be put somewhere else.</summary>
    private Item _lifted;
    /// <summary>Where the button went down on it, for as long as it hasn't come up.</summary>
    private Rectangle? _from;
    private Point _mouse;
    private bool _isByKeys;

    public bool IsOpen { get; private set; }

    public void Open(Journey journey) => IsOpen = true;

    public void Close() => (IsOpen, _lifted, _from) = (false, default, null);

    /// <summary>Hears how the belt is arranged now.</summary>
    public void Know(Belt belt) => _belt = belt;

    public Sorting Step(Input input, View view, Journey journey)
    {
        var cells = Cells(view, journey);
        _chosen = Math.Clamp(_chosen, 0, cells.Count - 1);
        _mouse = view.PixelAt(input.Mouse);
        var under = cells.FindIndex(c => IsShown(c) && c.At.Contains(_mouse));
        if (input.MouseMoved || input.LeftClicked) _isByKeys = false;
        if (input.MouseMoved && under >= 0) _chosen = under;

        var way = Grid.Arrows(input);
        if (way != default)
        {
            _isByKeys = true;
            _chosen = cells.IndexOf(Grid.Toward(cells, cells[_chosen], c => c.At, way));
            if (cells[_chosen].Place is null) _rows.Reveal(cells[_chosen].At, First);
            return default;
        }
        var chosen = cells[_chosen];
        var isAll = input.Down(Keys.LeftShift, Keys.RightShift);
        if (input.TappedPlace is { } wanted) return Settle(_lifted.IsNothing ? chosen.Item : _lifted, wanted);
        if (input.Tapped(Keys.Delete)) return PutDown(journey, _lifted.IsNothing ? chosen.Item : _lifted, isAll ? int.MaxValue : Chest.Pile);
        if (input.RightClicked)
        {
            var wasLifted = !_lifted.IsNothing;
            (_lifted, _from) = (default, null);
            return wasLifted || under < 0 ? default : PutDown(journey, cells[under].Item, isAll ? int.MaxValue : 1);
        }
        if (input.Tapped(Keys.Enter))
        {
            if (!_lifted.IsNothing) return Settle(_lifted, chosen.Place);
            _lifted = chosen.Item;
        }
        else if (input.LeftClicked)
        {
            if (!_lifted.IsNothing) return LetGo();
            if (under >= 0 && !cells[under].Item.IsNothing) (_lifted, _from) = (cells[under].Item, cells[under].At);
        }
        else if (input.LeftReleased && _from is { } from)
        {
            _from = null;
            // Let go where it was picked up, it stays on the end of the mouse until there is another click.
            if (!from.Contains(_mouse)) return LetGo();
        }
        return default;

        Sorting LetGo()
        {
            if (under >= 0) return Settle(_lifted, cells[under].Place);
            for (var n = 0; n < Belt.Across; n++) if (Hud.BeltCell(view, n).Contains(_mouse)) return Settle(_lifted, input.Row * Belt.Across + n);
            if (!Frame(view).Contains(_mouse)) return PutDown(journey, _lifted, isAll ? int.MaxValue : Chest.Pile);
            if (_mouse.X >= RestLeft(view) && _mouse.Y < Foot) return Settle(_lifted, null);
            // Between one place and the next it goes back to where it was.
            _lifted = default;
            return default;
        }
    }

    public void Draw(Journey journey, View view, in Palette p)
    {
        var (frame, left) = (Frame(view), Left(view));
        pen.Box(frame.X, frame.Y, frame.Width, frame.Height, Pen.Panel * 0.92f);
        pen.Box(frame.X, frame.Y, frame.Width, 1, Pen.Lit * 0.6f);
        _rows.DrawHead(journey, left, First);
        pen.Text("everything else", RestLeft(view), First - PackRows.Head, Pen.Quiet);
        var cells = Cells(view, journey);
        for (var row = 0; row < Belt.Rows; row++) pen.Text(Words.KeyFor(row), left, PlaceAt(view, row * Belt.Across).Y + 3, Pen.Quiet, Pen.Small);
        for (var n = 0; n < cells.Count; n++)
        {
            var (item, count, place, at) = cells[n];
            if (!IsShown(cells[n])) continue;
            if (place is null && !item.IsNothing) _rows.DrawThing(journey.Character, item, count, at, n == _chosen, p);
            else
            {
                Grid.DrawCell(pen, at, n == _chosen ? Pen.Lit : null);
                if (!item.IsNothing) Icons.DrawKept(batch, sheet, pen, journey, item, at, p);
                if (place is { } number) Grid.DrawKey(pen, at, number % Belt.Across);
            }
            if (!item.IsNothing && item == _lifted) pen.Box(at.X + 1, at.Y + 1, at.Width - 2, at.Height - 2, Pen.Panel * 0.7f);
        }
        // It is about what is on the end of the mouse, if anything is, and not what that is held over.
        var isLifted = !_lifted.IsNothing;
        var (about, y) = (isLifted ? new Cell(_lifted, journey.Has(_lifted), null, default) : _chosen < cells.Count ? cells[_chosen] : default, Foot);
        if (!about.Item.IsNothing)
        {
            var name = Words.Some(about.Item, Math.Max(1, about.Count));
            pen.Text(name, left, y, Pen.Lit);
            pen.Text(Words.Effect(about.Item), left + pen.Width(name) + 10, y, Pen.Quiet);
            var weight = about.Item == Tile.ClaimStone ? "weighs nothing" : about.Count == 0 ? "you have none left" : Words.Heft(about.Item, about.Count);
            pen.Text(weight, left, y + Line, Pen.Quiet);
            if (Grades.ToUse(about.Item) is var (kind, least)) pen.Text(Words.ToUse(kind, least), left + pen.Width(weight) + 14, y + Line, journey.Character.CanUse(about.Item) ? Pen.Good : Pen.Bad);
        }
        else pen.Text(about.Place is null ? "Anything put here is off your belt, and still in your pack." : "An empty place is for empty hands, which dig with the best tool you have.", left, y, Pen.Quiet);
        pen.Text("Drag a thing where you want it, or point at it and press its number.", left, y + 2 * Line, Pen.Quiet);
        pen.Text("Drag it out of here to put it down. Right click: one. Shift: all", left, y + 3 * Line, Pen.Quiet);
        if (!isLifted) return;
        var (x, up) = _isByKeys && _chosen < cells.Count ? (cells[_chosen].At.X + 7, cells[_chosen].At.Y - 5) : (_mouse.X - Icons.Size / 2, _mouse.Y - Icons.Size / 2);
        Icons.Draw(batch, sheet, _lifted, x, up, p);
    }

    /// <summary>Has something keep to a place, or with none, to the pack.</summary>
    private Sorting Settle(Item item, int? place)
    {
        (_lifted, _from) = (default, null);
        return item.IsNothing ? default : new Sorting(default, 0, place is { } at ? _belt.With(at, item) : _belt.Without(item));
    }

    private Sorting PutDown(Journey journey, Item item, int most)
    {
        (_lifted, _from) = (default, null);
        // A claim stone is only ever set down, and what has run out can only be forgotten.
        return item.IsNothing || item == Tile.ClaimStone ? default : journey.Has(item) == 0 ? Settle(item, null) : new Sorting(item, Math.Min(most, journey.Has(item)), null);
    }

    private static Rectangle Frame(View view) => new((view.Size.X - PackRows.Wide) / 2, Top, PackRows.Wide, Foot + 4 * Line + 5 - Top);

    private static int Left(View view) => Frame(view).X + PackRows.Edge;

    private static int RestLeft(View view) => Frame(view).Right - PackRows.Edge - RestAcross * Grid.Cell + 2;

    /// <summary>The row that is in reach without any key stands a little apart, as the last of them.</summary>
    private static Rectangle PlaceAt(View view, int place) =>
        Grid.Place(Left(view) + Labels, First + (place / Belt.Across == Belt.UsualRow ? Gap : 0), place % Belt.Across, place / Belt.Across);

    private bool IsShown(Cell cell) => cell.Place is not null || _rows.IsShown(cell.At, First);

    private List<Cell> Cells(View view, Journey journey)
    {
        List<(Item, int)> rest = [.. journey.Pack.List.Where(h => _belt.PlaceOf(h.Item) is null)];
        if (journey.Has(Tile.ClaimStone) > 0 && _belt.PlaceOf(Tile.ClaimStone) is null) rest.Add((Tile.ClaimStone, 1));
        // And somewhere to put the next.
        rest.Add(default);
        _rows.Settle(rest.Count);
        return
        [
            .. Enumerable.Range(0, Belt.Places).Select(n => new Cell(_belt[n], journey.Has(_belt[n]), n, PlaceAt(view, n))),
            .. _rows.Things(rest, RestLeft(view), First).Select(t => new Cell(t.Item, t.Count, null, t.Place)),
        ];
    }
}
