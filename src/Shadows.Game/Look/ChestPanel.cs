using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Hands;

namespace Shadows.Game.Look;

/// <summary>Something to be moved between a chest and a pack.</summary>
internal readonly record struct Haul(Item Item, int Count, bool Out);

/// <summary>The chest that is open, over what you carry. Choosing a thing in either sends it to the other.</summary>
internal sealed class ChestPanel(SpriteBatch batch, Sheet sheet, Pen pen)
{
    private const int Across = 20, Down = 2, RowsShown = 4, Edge = 12, Line = 15, Top = 66;
    private const int Wide = Across * Grid.Cell - 2 + 2 * Edge, ChestTop = Top + 26, PackTop = ChestTop + Down * Grid.Cell + 22;

    private readonly record struct Thing(Item Item, int Count, bool IsStored, Rectangle Place);

    /// <summary>Which place is chosen, on which side, and the first row of the pack in sight.</summary>
    private (bool IsStored, int Place) _chosen;
    private int _firstRow;

    public Haul? Step(Input input, View view, Journey journey, Chest chest)
    {
        var rows = (journey.Pack.Counts.Count + Across - 1) / Across;
        _firstRow = Math.Clamp(_firstRow, 0, Math.Max(0, rows - RowsShown));
        var all = Things(view, journey, chest);
        var mouse = view.PixelAt(input.Mouse);
        var under = all.Where(t => IsShown(t) && t.Place.Contains(mouse)).Cast<Thing?>().FirstOrDefault();
        if (input.MouseMoved && under is { } pointed) Choose(all, pointed);
        if (Chosen(all) is not { } chosen) return null;

        var way = Grid.Arrows(input);
        if (way != default)
        {
            Choose(all, chosen = Grid.Toward(all, chosen, t => t.Place, way));
            // The pack slides to keep what is chosen in sight.
            if (!chosen.IsStored) _firstRow += Math.Min(0, RowOf(chosen)) + Math.Max(0, RowOf(chosen) - RowsShown + 1);
            return null;
        }
        if (input.RightClicked && under is { } one) return new Haul(one.Item, 1, one.IsStored);
        if (!input.Tapped(Keys.Enter) && !(input.LeftClicked && under is not null)) return null;
        var thing = input.LeftClicked && under is { } clicked ? clicked : chosen;
        var most = thing.IsStored ? chest.Holds[thing.Item] : thing.Count;
        return new Haul(thing.Item, input.Down(Keys.LeftShift, Keys.RightShift) ? most : Math.Min(thing.Count, Chest.Pile), thing.IsStored);
    }

    public void Draw(Journey journey, View view, Chest chest, Mode mode, in Palette p)
    {
        var left = (view.Size.X - Wide) / 2;
        var all = Things(view, journey, chest);
        var rows = Math.Clamp((journey.Pack.Counts.Count + Across - 1) / Across, 1, RowsShown);
        var foot = PackTop + rows * Grid.Cell + 4;
        pen.Box(left, Top, Wide, foot + 2 * Line + 5 - Top, Pen.Panel * 0.92f);
        pen.Box(left, Top, Wide, 1, Pen.Lit * 0.6f);
        pen.Text(chest.IsDouble ? "double chest" : "chest", left + Edge, Top + 5, Pen.Lit);
        var used = $"{chest.PlacesUsed} of {chest.Places} places full";
        pen.Text(used, left + Wide - Edge - pen.Width(used), Top + 5, chest.PlacesUsed == chest.Places ? Pen.Bad : Pen.Ink);
        pen.Text("you carry", left + Edge, PackTop - 18, Pen.Quiet);

        for (var n = 0; n < chest.Places; n++) Grid.DrawCell(pen, ChestPlace(view, chest, n));
        var chosen = Chosen(all);
        foreach (var thing in all.Where(IsShown))
        {
            Grid.DrawCell(pen, thing.Place, thing == chosen ? Pen.Lit : null);
            Icons.Draw(batch, sheet, thing.Item, thing.Place.X + 2, thing.Place.Y + 2, p);
            if (thing.Count > 1) Grid.DrawCount(pen, thing.Place, thing.Count);
        }
        if (journey.Pack.Counts.Count == 0) pen.Text("nothing", left + Edge, PackTop + 2, Pen.Quiet);
        else if (journey.Pack.Counts.Count > RowsShown * Across) pen.Text("more: arrow keys", left + Wide - Edge - pen.Width("more: arrow keys"), PackTop - 18, Pen.Quiet);

        if (chosen is { } about)
        {
            var isFull = !about.IsStored && chest.RoomFor(about.Item) == 0;
            pen.Text(Words.Of(about.Item), left + Edge, foot, Pen.Lit);
            var note = isFull ? "There is no more room for it." : $"Click or Enter: {(about.IsStored ? "take" : "put in")} {(about.Count > 1 ? "a pile" : "it")}. Right click: one. Shift: all";
            pen.Text(note, left + Wide - Edge - pen.Width(note), foot, isFull ? Pen.Bad : Pen.Quiet);
        }
        pen.Text(Words.Keeping(journey.LandOf(chest), mode), left + Edge, foot + Line, Pen.Quiet);
    }

    private Thing? Chosen(List<Thing> all)
    {
        var side = all.Where(t => t.IsStored == _chosen.IsStored).ToList();
        // What was chosen may have all gone across.
        if (side.Count == 0) side = all;
        return side.Count == 0 ? null : side[Math.Clamp(_chosen.Place, 0, side.Count - 1)];
    }

    private void Choose(List<Thing> all, Thing thing) => _chosen = (thing.IsStored, all.Where(t => t.IsStored == thing.IsStored).ToList().IndexOf(thing));

    private List<Thing> Things(View view, Journey journey, Chest chest) =>
    [
        .. chest.Piles.Select((pile, n) => new Thing(pile.Item, pile.Count, true, ChestPlace(view, chest, n))),
        .. journey.Pack.List.Select((held, n) => new Thing(held.Item, held.Count, false, Grid.Place((view.Size.X - Wide) / 2 + Edge, PackTop, n % Across, n / Across - _firstRow))),
    ];

    /// <summary>Two chests side by side are drawn as wide as two, and one as wide as one.</summary>
    private static Rectangle ChestPlace(View view, Chest chest, int n)
    {
        var wide = chest.Places / Down;
        return Grid.Place((view.Size.X - wide * Grid.Cell + 2) / 2, ChestTop, n % wide, n / wide);
    }

    private static int RowOf(Thing thing) => (thing.Place.Y - PackTop) / Grid.Cell;

    private static bool IsShown(Thing thing) => thing.IsStored || (thing.Place.Y >= PackTop && RowOf(thing) < RowsShown);
}
