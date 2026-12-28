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
    private const int Down = 2, Edge = PackRows.Edge, Wide = PackRows.Wide, Line = 15, Top = 66;
    private const int ChestTop = Top + 26, PackTop = ChestTop + Down * Grid.Cell + 4 + PackRows.Head;

    private readonly record struct Thing(Item Item, int Count, bool IsStored, Rectangle Place);

    private readonly PackRows _rows = new(batch, sheet, pen, shown: 4);
    /// <summary>Which place is chosen, and on which side.</summary>
    private (bool IsStored, int Place) _chosen;

    public Haul? Step(Input input, View view, Journey journey, Chest chest)
    {
        var all = Things(view, journey, chest);
        var mouse = view.PixelAt(input.Mouse);
        var under = all.Where(t => IsShown(t) && t.Place.Contains(mouse)).Cast<Thing?>().FirstOrDefault();
        if (input.MouseMoved && under is { } pointed) Choose(all, pointed);
        if (Chosen(all) is not { } chosen) return null;

        var way = Grid.Arrows(input);
        if (way != default)
        {
            Choose(all, chosen = Grid.Toward(all, chosen, t => t.Place, way));
            if (!chosen.IsStored) _rows.Reveal(chosen.Place, PackTop);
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
        var foot = PackTop + _rows.Tall + 4;
        pen.Box(left, Top, Wide, foot + 2 * Line + 5 - Top, Pen.Panel * 0.92f);
        pen.Box(left, Top, Wide, 1, Pen.Lit * 0.6f);
        pen.Text(chest.IsDouble ? "double chest" : "chest", left + Edge, Top + 5, Pen.Lit);
        var used = $"{chest.PlacesUsed} of {chest.Places} places full";
        pen.Text(used, left + Wide - Edge - pen.Width(used), Top + 5, chest.PlacesUsed == chest.Places ? Pen.Bad : Pen.Ink);
        _rows.DrawHead(journey, left + Edge, PackTop);
        if (journey.Pack.Counts.Count == 0) pen.Text("nothing", left + Edge, PackTop + 2, Pen.Quiet);

        for (var n = 0; n < chest.Places; n++) Grid.DrawCell(pen, ChestPlace(view, chest, n));
        var chosen = Chosen(all);
        foreach (var thing in all.Where(IsShown)) _rows.DrawThing(journey.Character, thing.Item, thing.Count, thing.Place, thing == chosen, p);

        if (chosen is { } about)
        {
            var isFull = about.IsStored ? journey.RoomFor(about.Item) == 0 : chest.RoomFor(about.Item) == 0;
            pen.Text(Words.Of(about.Item), left + Edge, foot, Pen.Lit);
            var note = isFull ? about.IsStored ? "You can't carry any more." : "There is no more room for it." : $"Click or Enter: {(about.IsStored ? "take" : "put in")} {(about.Count > 1 ? "a pile" : "it")}. Right click: one. Shift: all";
            pen.Text(note, left + Wide - Edge - pen.Width(note), foot, isFull ? Pen.Bad : Pen.Quiet);
        }
        pen.Text(Words.Keeping(journey.LandOf(chest), mode, journey.Team.Count > 0), left + Edge, foot + Line, Pen.Quiet);
    }

    private Thing? Chosen(List<Thing> all)
    {
        var side = all.Where(t => t.IsStored == _chosen.IsStored).ToList();
        // What was chosen may have all gone across.
        if (side.Count == 0) side = all;
        return side.Count == 0 ? null : side[Math.Clamp(_chosen.Place, 0, side.Count - 1)];
    }

    private void Choose(List<Thing> all, Thing thing) => _chosen = (thing.IsStored, all.Where(t => t.IsStored == thing.IsStored).ToList().IndexOf(thing));

    private List<Thing> Things(View view, Journey journey, Chest chest)
    {
        var pack = journey.Pack.List;
        _rows.Settle(pack.Count);
        return
        [
            .. chest.Piles.Select((pile, n) => new Thing(pile.Item, pile.Count, true, ChestPlace(view, chest, n))),
            .. _rows.Things(pack, (view.Size.X - Wide) / 2 + Edge, PackTop).Select(held => new Thing(held.Item, held.Count, false, held.Place)),
        ];
    }

    /// <summary>Two chests side by side are drawn as wide as two, and one as wide as one.</summary>
    private static Rectangle ChestPlace(View view, Chest chest, int n)
    {
        var wide = chest.Places / Down;
        return Grid.Place((view.Size.X - wide * Grid.Cell + 2) / 2, ChestTop, n % wide, n / wide);
    }

    private bool IsShown(Thing thing) => thing.IsStored || _rows.IsShown(thing.Place, PackTop);
}
