using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Hands;

namespace Shadows.Game.Look;

/// <summary>Something to be moved between a chest and a pack.</summary>
internal readonly record struct Haul(Item Item, int Count, bool Out);

/// <summary>
/// The chest that is open, over what you carry, or whatever else has things put in it. Choosing a thing in either sends it to
/// the other.
/// </summary>
internal sealed class ChestPanel(SpriteBatch batch, Sheet sheet, Pen pen)
{
    private const int Down = 2, Edge = PackRows.Edge, Wide = PackRows.Wide, Line = 15, Top = 66;
    /// <summary>As many places as go in one row. More than that go in two.</summary>
    private const int OneRow = 10;
    private const int ChestTop = Top + 26, PackTop = ChestTop + Down * Grid.Cell + 4 + PackRows.Head;

    private readonly record struct Thing(Item Item, int Count, bool IsStored, Rectangle Place);

    private readonly PackRows _rows = new(batch, sheet, pen, shown: 4);
    /// <summary>Which place is chosen, and on which side.</summary>
    private (bool IsStored, int Place) _chosen;
    private (StoreKind Kind, int X, int Row) _about;

    public Haul? Step(Input input, Glass glass, Journey journey, Chest chest)
    {
        var all = Things(glass, journey, chest);
        if (_about != (chest.Kind, chest.X, chest.Row))
        {
            _about = (chest.Kind, chest.X, chest.Row);
            // To begin with, the first thing that would go in.
            if (all.Find(t => !t.IsStored && chest.Takes(t.Item)) is { Count: > 0 } first) Choose(all, first);
        }
        var mouse = glass.PixelAt(input.Mouse);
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

    public void Draw(Journey journey, Glass glass, Chest chest, Mode mode, in Palette p)
    {
        var left = (glass.Size.X - Wide) / 2;
        var all = Things(glass, journey, chest);
        var foot = PackTop + _rows.Tall + 4;
        pen.Board(new Rectangle(left, Top, Wide, foot + 2 * Line + 9 - Top));
        pen.Text(Words.Of(chest), left + Edge, Top + 5, Pen.Lit);
        var used = $"{chest.PlacesUsed}/{chest.Places}";
        pen.Text(used, left + Wide - Edge - pen.Width(used), Top + 5, chest.PlacesUsed == chest.Places ? Pen.Bad : Pen.Ink);
        _rows.DrawHead(journey, left + Edge, PackTop);
        if (journey.Pack.Counts.Count == 0) pen.Text("nothing", left + Edge, PackTop + 2, Pen.Quiet);

        for (var n = 0; n < chest.Places; n++) Grid.DrawCell(pen, ChestPlace(glass, chest, n));
        if (Words.Doing(chest, journey) is var (doing, isDoing)) pen.Centred(doing, glass.Size.X / 2, ChestTop + Grid.Cell + 3, isDoing ? Pen.Good : Pen.Quiet);
        var chosen = Chosen(all);
        foreach (var thing in all.Where(IsShown))
        {
            _rows.DrawThing(journey.Character, thing.Item, thing.Count, thing.Place, thing == chosen, p);
            // What would never go in is there to be seen, and no more.
            if (!thing.IsStored && !chest.Takes(thing.Item)) pen.Box(thing.Place.X + 1, thing.Place.Y + 1, thing.Place.Width - 2, thing.Place.Height - 2, Pen.Panel * 0.7f);
        }

        if (chosen is { } about)
        {
            var isWrong = !about.IsStored && !chest.Takes(about.Item);
            var isFull = !isWrong && (about.IsStored ? journey.RoomFor(about.Item) == 0 : chest.RoomFor(about.Item) == 0);
            pen.Text(Words.Of(about.Item), left + Edge, foot, Pen.Lit);
            if ((isWrong ? Words.Refuses(chest.Kind) : isFull ? about.IsStored ? "You can't carry any more." : "It is full." : null) is { } note) pen.Text(note, left + Wide - Edge - pen.Width(note), foot, isFull ? Pen.Bad : Pen.Quiet);
            else
            {
                (string Keys, string Does)[] ways = [(Pen.LeftButton, about.IsStored ? "take" : "put in"), (Pen.RightButton, "one"), ("Shift", "all")];
                var x = left + Wide - Edge + 12;
                foreach (var (keys, does) in ways.Reverse()) pen.Hint(keys, does, x -= pen.HintWidth(keys, does) + 12, foot + 1, Pen.Quiet);
            }
        }
        pen.Text(Words.Keeping(journey.LandOf(chest), mode, journey.Team.Count > 0), left + Edge, foot + Line + 1, Pen.Quiet);
    }

    private Thing? Chosen(List<Thing> all)
    {
        var side = all.Where(t => t.IsStored == _chosen.IsStored).ToList();
        // What was chosen may have all gone across.
        if (side.Count == 0) side = all;
        return side.Count == 0 ? null : side[Math.Clamp(_chosen.Place, 0, side.Count - 1)];
    }

    private void Choose(List<Thing> all, Thing thing) => _chosen = (thing.IsStored, all.Where(t => t.IsStored == thing.IsStored).ToList().IndexOf(thing));

    private List<Thing> Things(Glass glass, Journey journey, Chest chest)
    {
        var pack = journey.Pack.List;
        _rows.Settle(pack.Count);
        return
        [
            .. chest.Piles.Select((pile, n) => new Thing(pile.Item, pile.Count, true, ChestPlace(glass, chest, n))),
            .. _rows.Things(pack, (glass.Size.X - Wide) / 2 + Edge, PackTop).Select(held => new Thing(held.Item, held.Count, false, held.Place)),
        ];
    }

    /// <summary>Two chests side by side are drawn as wide as two, and one as wide as one.</summary>
    private static Rectangle ChestPlace(Glass glass, Chest chest, int n)
    {
        var wide = chest.Places <= OneRow ? chest.Places : chest.Places / Down;
        return Grid.Place((glass.Size.X - wide * Grid.Cell + 2) / 2, ChestTop, n % wide, n / wide);
    }

    private bool IsShown(Thing thing) => thing.IsStored || _rows.IsShown(thing.Place, PackTop);
}
