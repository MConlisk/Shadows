using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game.Hands;

namespace Shadows.Game.Look;

/// <summary>What was asked of the workshop just now: something made, some number of times, or a bench made better.</summary>
internal readonly record struct Order(Recipe? Make, int Times, Station? Upgrade);

/// <summary>
/// Where things are made. It shows one bench at a time out of those within reach, and everything that bench will ever make,
/// so what the next level is for can be seen before paying for it.
/// </summary>
internal sealed class Workshop(SpriteBatch batch, Sheet sheet, Pen pen) : IPanel
{
    private const int Wide = 476, Edge = 12, Line = 15, Top = 66;

    private Station _at;
    private Recipe? _chosen;

    public bool IsOpen { get; private set; }

    public void Open(Journey journey)
    {
        IsOpen = true;
        if (_at == Station.Hands || journey.BenchNear(_at) is null) Show(Near(journey).Last());
    }

    public void Close() => IsOpen = false;

    public Order Step(Input input, View view, Journey journey)
    {
        var near = Near(journey);
        // They walked away from it.
        if (!near.Contains(_at)) Show(near[^1]);
        if (input.Tapped(Keys.Tab)) Show(near[(near.IndexOf(_at) + 1) % near.Count]);

        var mouse = view.PixelAt(input.Mouse);
        if (input.LeftClicked)
            foreach (var (station, place) in Tabs(view, near)) if (place.Contains(mouse)) Show(station);

        var cells = Cells(view);
        var under = cells.FirstOrDefault(c => c.Place.Contains(mouse)).Recipe;
        if (input.MouseMoved && under is not null) _chosen = under;
        var way = Grid.Arrows(input);
        if (way != default) _chosen = Grid.Toward(cells, cells.Find(c => c.Recipe == _chosen), c => c.Place, way).Recipe;

        if ((input.Tapped(Keys.U) || (input.LeftClicked && UpgradePlace(view).Contains(mouse))) && NextLevel(journey) is not null) return new Order(null, 0, _at);
        var pressed = input.Tapped(Keys.Enter) || (input.LeftClicked && under is not null);
        return pressed && _chosen is { } recipe && journey.IsAtBenchFor(recipe) ? new Order(recipe, input.Down(Keys.LeftShift, Keys.RightShift) ? 5 : 1, null) : default;
    }

    public void Draw(Journey journey, View view, in Palette p)
    {
        var (left, y) = (Left(view), Top);
        var near = Near(journey);
        if (!near.Contains(_at)) return;
        var level = _at == Station.Hands ? 1 : journey.BenchNear(_at)!.Value.Level;
        var you = journey.Character;
        var carried = pen.Wrap($"You carry {Words.Load(journey.Pack.Weight, you.Carries)}: {Carried(journey)}", Wide - 2 * Edge).ToArray();
        pen.Box(left, y, Wide, Foot(view, journey) + carried.Length * Line + 6 - y, Pen.Panel * 0.92f);
        pen.Box(left, y, Wide, 1, Pen.Lit * 0.6f);
        foreach (var (station, place) in Tabs(view, near)) pen.Text(Words.Tab(station), place.X, place.Y, station == _at ? Pen.Lit : Pen.Quiet);
        if (_at != Station.Hands)
        {
            var shown = $"level {level} of {Craft.TopLevel(_at)}";
            pen.Text(shown, left + Wide - Edge - pen.Width(shown), y + 5, Pen.Ink);
        }

        foreach (var (recipe, place) in Cells(view))
        {
            var open = recipe.Level <= level && you.CanMake(recipe);
            Grid.DrawCell(pen, place, recipe == _chosen ? Pen.Lit : open && journey.Pack.Holds(recipe.Needs) ? Pen.Good * 0.8f : null);
            Icons.Draw(batch, sheet, recipe.Makes, place.X + 2, place.Y + 2, p, open ? 1 : 0.3f);
            if (recipe.Count > 1) Grid.DrawCount(pen, place, recipe.Count);
        }

        if (_chosen is { } chosen)
        {
            y = About(view);
            pen.Text(Words.Some(chosen.Makes, chosen.Count), left + Edge, y, Pen.Lit);
            var effect = Words.Effect(chosen.Makes);
            pen.Text(effect, left + Edge + pen.Width(Words.Some(chosen.Makes, chosen.Count)) + 10, y, Pen.Quiet);
            DrawNeeds(chosen.Needs, journey.Pack, left + Edge, y + Line + 1, p);
            var note = chosen.Level > level ? $"Needs level {chosen.Level}" : !you.CanMake(chosen) ? "You can't make this" : journey.Pack.Holds(chosen.Needs) ? "Enter: make. Shift: five" : "not enough yet";
            pen.Text(note, left + Wide - Edge - pen.Width(note), y + Line + 3, chosen.Level > level || !you.CanMake(chosen) ? Pen.Bad : Pen.Quiet);
            var x = left + Edge;
            foreach (var (words, isMet) in Words.Asks(chosen, you))
            {
                pen.Text(words, x, y + 2 * Line + 4, isMet ? Pen.Good : Pen.Bad);
                x += pen.Width(words) + 14;
            }
        }
        if (NextLevel(journey) is { } next)
        {
            var place = UpgradePlace(view);
            var needs = Craft.Upgrade(_at, next);
            pen.Box(place.X, place.Y, place.Width, place.Height, (journey.Pack.Holds(needs) ? Pen.Good : new Color(90, 92, 112)) * 0.22f);
            pen.Text($"U  upgrade to level {next}", place.X + 6, place.Y + 3, journey.Pack.Holds(needs) ? Pen.Good : Pen.Quiet);
            DrawNeeds(needs, journey.Pack, place.X + 170, place.Y + 2, p);
        }
        y = Foot(view, journey);
        foreach (var line in carried)
        {
            pen.Text(line, left + Edge, y, Pen.Quiet);
            y += Line;
        }
    }

    private void DrawNeeds(IReadOnlyList<(Item Item, int Count)> needs, Pack pack, int x, int y, in Palette p)
    {
        foreach (var (item, count) in needs)
        {
            Icons.Draw(batch, sheet, item, x, y, p);
            var words = $"{pack[item]}/{count} {Words.Of(item)}";
            pen.Text(words, x + 19, y + 1, pack[item] >= count ? Pen.Good : Pen.Bad);
            x += 30 + pen.Width(words);
        }
    }

    private int? NextLevel(Journey journey) => _at != Station.Hands && journey.BenchNear(_at) is var (_, level) && level < Craft.TopLevel(_at) ? level + 1 : null;

    private void Show(Station station) => (_at, _chosen) = (station, Craft.At(station)[0]);

    private static int Left(View view) => (view.Size.X - Wide) / 2;

    private static List<Station> Near(Journey journey) => [.. Enum.GetValues<Station>().Where(s => s == Station.Hands || journey.BenchNear(s) is not null)];

    private IEnumerable<(Station Station, Rectangle Place)> Tabs(View view, List<Station> near)
    {
        var x = Left(view) + Edge;
        foreach (var station in near)
        {
            var wide = pen.Width(Words.Tab(station));
            yield return (station, new Rectangle(x, Top + 5, wide, 16));
            x += wide + 14;
        }
    }

    /// <summary>Gear in a table, a column to each grade and a row to each kind. Anything else in a row beneath.</summary>
    private List<(Recipe Recipe, Rectangle Place)> Cells(View view)
    {
        var recipes = Craft.At(_at);
        var gears = recipes.Select(r => GearOf(r.Makes)).OfType<(Gear Gear, Grade Grade)>().ToList();
        var kinds = gears.Select(g => g.Gear).Distinct().Order().ToList();
        var grades = gears.Select(g => g.Grade).Distinct().Order().ToList();
        var others = 0;
        return [.. recipes.Select(r =>
        {
            var (column, row) = GearOf(r.Makes) is var (gear, grade) ? (grades.IndexOf(grade), kinds.IndexOf(gear)) : (others++, kinds.Count);
            return (r, Grid.Place(Left(view) + Edge, Top + 28, column, row));
        })];

        // There is only the one kind of wire cutter, so it needs no row to itself.
        static (Gear Gear, Grade Grade)? GearOf(Item item) => item == Item.Cutter ? null : item.AsGear;
    }

    private int About(View view) => Cells(view).Max(c => c.Place.Bottom) + 8;
    private Rectangle UpgradePlace(View view) => new(Left(view) + Edge - 6, About(view) + 55, Wide - 2 * Edge + 12, 21);
    private int Foot(View view, Journey journey) => About(view) + (NextLevel(journey) is null ? 55 : 83);

    /// <summary>What the belt doesn't show: the makings, and the gear that is in use.</summary>
    private static string Carried(Journey journey)
    {
        var gear = Enum.GetValues<Gear>().Where(g => journey.Best(g) is not null).Select(g => Words.Of(new Item(g, journey.Best(g)!.Value)));
        var makings = journey.Pack.Counts.Where(c => c.Key.AsGood is not null || c.Key == Part.Wire || c.Key == Tile.Coal || c.Key == Tile.Crystal || c.Key == Tile.Umbrite).Select(c => $"{c.Value} {Words.Of(c.Key)}");
        string[] all = [.. makings, .. gear];
        return all.Length == 0 ? "no tools yet, and nothing to wear." : $"{string.Join(", ", all)}.";
    }
}
