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
internal sealed class Workshop(SpriteBatch batch, Sheet sheet, Pen pen)
{
    private const int Wide = 476, Cell = 22, Edge = 12, Line = 15, Top = 66;

    private Station _at;
    private Recipe? _chosen;

    public bool IsOpen { get; private set; }

    public void Toggle(Journey journey)
    {
        IsOpen = !IsOpen;
        if (IsOpen && (_at == Station.Hands || journey.BenchNear(_at) is null)) Show(Near(journey).Last());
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
        var (across, down) = ((input.Tapped(Keys.Right) ? 1 : 0) - (input.Tapped(Keys.Left) ? 1 : 0), (input.Tapped(Keys.Down) ? 1 : 0) - (input.Tapped(Keys.Up) ? 1 : 0));
        if (across != 0 || down != 0) Move(cells, across, down);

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
        var carried = pen.Wrap($"You carry {Carried(journey.Pack)}", Wide - 2 * Edge).ToArray();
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
            var open = recipe.Level <= level;
            pen.Box(place.X, place.Y, Cell - 2, Cell - 2, recipe == _chosen ? Pen.Lit : open && journey.Pack.Holds(recipe.Needs) ? Pen.Good * 0.8f : new Color(60, 62, 82));
            pen.Box(place.X + 1, place.Y + 1, Cell - 4, Cell - 4, new Color(18, 18, 30));
            Icons.Draw(batch, sheet, recipe.Makes, place.X + 2, place.Y + 2, p, open ? 1 : 0.3f);
            if (recipe.Count > 1) pen.Text($"{recipe.Count}", place.Right - 4 - pen.Width($"{recipe.Count}", Pen.Small), place.Bottom - 12, Pen.Ink, Pen.Small);
        }

        if (_chosen is { } chosen)
        {
            y = About(view);
            pen.Text(Words.Some(chosen.Makes, chosen.Count), left + Edge, y, Pen.Lit);
            var effect = Words.Effect(chosen.Makes);
            pen.Text(effect, left + Edge + pen.Width(Words.Some(chosen.Makes, chosen.Count)) + 10, y, Pen.Quiet);
            DrawNeeds(chosen.Needs, journey.Pack, left + Edge, y + Line + 1, p);
            var note = chosen.Level > level ? $"Needs level {chosen.Level}" : journey.Pack.Holds(chosen.Needs) ? "Enter: make. Shift: five" : "not enough yet";
            pen.Text(note, left + Wide - Edge - pen.Width(note), y + Line + 3, chosen.Level > level ? Pen.Bad : Pen.Quiet);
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

    private void Move(List<(Recipe Recipe, Rectangle Place)> cells, int across, int down)
    {
        var from = cells.FirstOrDefault(c => c.Recipe == _chosen).Place;
        var ahead = cells.Where(c => across != 0 ? Math.Sign(c.Place.X - from.X) == across && c.Place.Y == from.Y : Math.Sign(c.Place.Y - from.Y) == down).ToArray();
        if (ahead.Length > 0) _chosen = ahead.MinBy(c => Math.Abs(c.Place.X - from.X) + 8 * Math.Abs(c.Place.Y - from.Y)).Recipe;
    }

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
        var kinds = recipes.Where(r => r.Makes.AsGear is not null).Select(r => r.Makes.AsGear!.Value.Gear).Distinct().Order().ToList();
        var grades = recipes.Where(r => r.Makes.AsGear is not null).Select(r => r.Makes.AsGear!.Value.Grade).Distinct().Order().ToList();
        var others = 0;
        return [.. recipes.Select(r =>
        {
            var (column, row) = r.Makes.AsGear is var (gear, grade) ? (grades.IndexOf(grade), kinds.IndexOf(gear)) : (others++, kinds.Count);
            return (r, new Rectangle(Left(view) + Edge + column * Cell, Top + 28 + row * Cell, Cell - 2, Cell - 2));
        })];
    }

    private int About(View view) => Cells(view).Max(c => c.Place.Bottom) + 8;
    private Rectangle UpgradePlace(View view) => new(Left(view) + Edge - 6, About(view) + 40, Wide - 2 * Edge + 12, 21);
    private int Foot(View view, Journey journey) => About(view) + (NextLevel(journey) is null ? 40 : 68);

    /// <summary>What the belt doesn't show: the makings, and the best of each kind of gear.</summary>
    private static string Carried(Pack pack)
    {
        var gear = Enum.GetValues<Gear>().Where(g => pack.Best(g) is not null).Select(g => Words.Of(new Item(g, pack.Best(g)!.Value)));
        var makings = pack.Counts.Where(c => c.Key.AsGood is not null || c.Key == Tile.Coal || c.Key == Tile.Crystal).Select(c => $"{c.Value} {Words.Of(c.Key)}");
        string[] all = [.. makings, .. gear];
        return all.Length == 0 ? "no tools yet, and nothing to wear." : $"{string.Join(", ", all)}.";
    }
}
