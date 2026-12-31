using Shadows.Core.Worlds;

namespace Shadows.Core.Generation;

/// <summary>A place drawn from end to end.</summary>
/// <param name="Yard">The first column of it where the ground is levelled, and how many there are.</param>
/// <param name="Door">Where to stand to go in.</param>
internal sealed record Drawing(Sketch Sketch, (int First, int Wide) Yard, int Door);

/// <summary>
/// How each kind of <see cref="Site"/> is put together. The small ones have a plan, and are much alike wherever they are. The
/// big ones are made up as they go, a room at a time, and no two are the same.
///
/// Anyone who comes in has to be able to get out again, whatever they carry: every floor can be reached from the door on
/// foot and by ladder, both ways, and nothing that can't be broken is ever in between. Nor may one keep anybody from
/// getting past who is only on their way somewhere, since they can't dig through it: there is a way through every one of
/// them, or over the top, from either side.
/// </summary>
internal static class Blueprints
{
    /// <summary>Columns at each end that slope to meet the land outside.</summary>
    public const int Apron = 5;
    /// <summary>How thick the walls are that nobody can break.</summary>
    private const int Thick = 2;

    // No deeper than anyone can jump out of.
    private static readonly string[] Fountain =
    [
        "     ,,,,,,,,,,,,,,     ",
        "     ,,,,,,,,,,,,,,     ",
        "     ,,,,,,,,,,,,,,     ",
        "     ,,,,,,,,,,,,,,     ",
        "     ,,,,,,%%,,,,,,     ",
        "     ,O,,,,%%,,,,,,     ",
        "     ,O,,,,%%,,,,O,     ",
        "  OO OO~~~~%%~~0~OO OO  ",
        "     OOOOOOOOOOOOOO     ",
    ];

    private static readonly string[] Shrine =
    [
        "     ,,,,,,,,,,,,,,,,,,,,     ",
        "     ,,,,,OO,,OOO,,,O,,,,     ",
        "     ,,,,OOOOOOOOOOOO,,,,     ",
        "     ,,,,,|,,,,,,,,|,,,,,     ",
        "     ,,,,,|,,,,,,,,|,,,,,     ",
        "     ,O,,,|,,,,,,,,|,,,,,     ",
        "     ,O,,,|,,,,,,,,|,,,O,     ",
        "     ,O,,,|,,,,,,,,|,,,O,     ",
        "  OO OOOOOOOOOHOOOOOOOOOO OO  ",
        "              H               ",
        "          ....H........       ",
        "          ....H........       ",
        "          ....H........       ",
        "          .o..H........       ",
        "          ....H........       ",
        "          ....H........<      ",
        "          ....H.....1..       ",
        "               ^^^^           ",
    ];

    private static readonly string[] GateTower =
    [
        "=,,,,,,,,,,=",
        "=,,A,,,,A,,=",
        "======H=====",
        ",#....H...#,",
        ",#....H...#,",
        ",#..o.H...#,",
        ",#....H...#,",
        ",#....H...#,",
        ",#.b..H...#,",
        ",#####H####,",
        ",.....H....,",
        ",.....H....,",
        ",.....H....,",
        ",.....H....,",
        ",.....H....,",
        "############",
    ];

    private static readonly string[] Yard =
    [
        ",,,,,,,,,",
        ",,,,,,,,,",
        ",,,,,,,,,",
        ",,,,,,,,,",
        ",,,,,,,,,",
        ",,,,,,,,,",
        ",,,,*,,,,",
        ",,,,|,,,,",
        ",,,,|,,,,",
        ",,B,|,,,,",
        "#########",
    ];

    private static readonly string[] Hall =
    [
        ",,,,,,,,,,,,======,,,,,,,,,,,,",
        ",,,,,,,,,===......===,,,,,,,,,",
        ",,,,,,===............===,,,,,,",
        ",,,===..................===,,,",
        "===.....o............o.....===",
        ",,=........................=,,",
        ",,=........................=,,",
        ",,=........................=,,",
        ",,..........................,,",
        ",,..........................,,",
        ",,..........................,,",
        ",,..........................,,",
        ",,..b............c......b...,,",
        "#############H################",
        "             H                ",
        "    .........H...........     ",
        "    .........H...........     ",
        "    ..o......H.......o...     ",
        "    .........H...........     ",
        "    .........H...........     ",
        "    .........H...........     ",
        "    .2..3....H..b.....2..     ",
    ];

    public static int WideOf(SiteKind kind) => kind switch
    {
        SiteKind.Fountain => Fountain[0].Length,
        SiteKind.Shrine => Shrine[0].Length,
        SiteKind.Watchtower => 28,
        SiteKind.Mine => 226,
        SiteKind.Fortress or SiteKind.DemonFortress => 92,
        SiteKind.KingdomOfChaos => 148,
        SiteKind.ThroneOfDarkness => 88,
        SiteKind.Hold => 2 * (Apron + GateTower[0].Length + Yard[0].Length) + Hall[0].Length,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static Drawing Of(SiteKind kind, Dice dice)
    {
        var drawing = kind switch
        {
            SiteKind.Fountain => FromPlan(Fountain, 1, 14),
            SiteKind.Shrine => FromPlan(Shrine, 9, 14),
            SiteKind.Watchtower => Watchtower(dice),
            SiteKind.Mine => Mine(dice),
            SiteKind.Fortress or SiteKind.DemonFortress or SiteKind.KingdomOfChaos or SiteKind.ThroneOfDarkness => Keep(dice, kind),
            _ => Hold(),
        };
        // West for east is as good as another of everything.
        return dice.Chance(0.5f) ? drawing.Mirrored() : drawing;
    }

    private static Drawing Mirrored(this Drawing d)
    {
        d.Sketch.Mirror();
        return d with { Yard = (d.Sketch.Wide - d.Yard.First - d.Yard.Wide, d.Yard.Wide), Door = d.Sketch.Turned(d.Door) };
    }

    private static Drawing FromPlan(string[] plan, int under, int door)
    {
        var sketch = new Sketch(plan[0].Length, under - plan.Length, under + 4);
        sketch.Draw(0, plan, under);
        sketch.Wall(Thick);
        return new(sketch, (0, plan[0].Length), door);
    }

    /// <summary>
    /// Where the dead of a ruin are when they get up again. The first of them is beside the best of what there is in it, and the
    /// others are as far from each other as there is room for, so there is no part of it that has none.
    /// </summary>
    public static IEnumerable<(Spot At, Post Post)> Haunt(SiteKind kind, Drawing drawing, Dice dice)
    {
        const int wayIn = 5, looks = 14;
        var (sketch, door) = (drawing.Sketch, drawing.Sketch.Turned(drawing.Door));
        // Where there is no inside to speak of, they are round the outside of it.
        var floors = Floors(Apron) is { Length: > 0 } inside ? inside : Floors(1, isOutside: true);
        if (floors.Length == 0) return [];
        var best = sketch.Chests.MaxBy(c => c.Worth).At;
        var stands = new List<Spot> { floors.MinBy(at => Apart(at, best)) };
        while (stands.Count < DeadIn(kind)) stands.Add(Enumerable.Range(0, looks).Select(_ => floors[dice.Next(floors.Length)]).MaxBy(at => stands.Min(s => Apart(at, s))));
        return stands.Select((at, n) => (at, n % 3 == 1 ? Post.Ghast : Post.Skeleton));

        Spot[] Floors(int margin, bool isOutside = false) => [.. sketch.FindFloors(margin, isOutside).Where(at => Math.Abs(at.X - door) > wayIn || at.Row < -8 || at.Row > 0)];

        // A floor up or down is further than it looks.
        static int Apart(Spot a, Spot b) => Math.Abs(a.X - b.X) + 2 * Math.Abs(a.Row - b.Row);
    }

    private static int DeadIn(SiteKind kind) => kind switch
    {
        SiteKind.Fountain => 2, SiteKind.Shrine => 3, SiteKind.Watchtower => 4, SiteKind.Mine => 9, SiteKind.Fortress => 12,
        SiteKind.DemonFortress => 14, SiteKind.KingdomOfChaos => 18, SiteKind.ThroneOfDarkness => 10, _ => 0,
    };

    /// <summary>One room on top of another, and one under them. Whatever was over the topmost has come down.</summary>
    private static Drawing Watchtower(Dice dice)
    {
        const int west = 10, across = 8, storey = 7;
        var floors = dice.Between(3, 4);
        var sketch = new Sketch(WideOf(SiteKind.Watchtower), -(floors + 1) * storey - 4, 12);
        sketch.Open(Apron, -7, west - Thick - Apron, 7);
        for (var n = 0; n < floors; n++)
        {
            var floor = -n * storey;
            if (n < floors - 1) sketch.Room(west, floor - storey + 1, across, storey - 1);
            else sketch.Open(west, floor - storey - 3, across, storey + 3);
            if (n == 0) continue;
            sketch.Fill(west, floor, across, 1, Tile.OldBrick);
            Climb(sketch, n % 2 == 0 ? west : west + across - 1, floor, floor + storey - 1);
        }
        sketch.Room(west - Thick, -5, Thick, 5);
        sketch.Room(west + across, -5, Thick, 5);
        sketch.Open(west + across + Thick, -7, sketch.Wide - Apron - west - across - Thick, 7);
        // What is left of the walls at the top, no two stones of it as high as each other.
        foreach (var c in new[] { west - 2, west - 1, west + across, west + across + 1 }) sketch.Fill(c, -floors * storey + 3 - dice.Next(5), 1, 5 + storey, Tile.OldStone);
        var top = -(floors - 1) * storey;
        var end = floors % 2 == 0 ? west + 1 : west + across - 2;
        sketch.Chest(end, top - 1, 1);
        sketch.Fill(west + 3, top, 2, 1, Tile.Spikes);
        // On the way up, somebody left something for whoever came after them.
        sketch.Set(west + across, -storey - 2, Tile.DartThrower);

        sketch.Room(west, 2, across, 6);
        Climb(sketch, west + 1, 0, 7);
        sketch.Fill(west + 3, 8, 3, 1, Tile.Spikes);
        sketch.Chest(west + across - 1, 7, 1);
        sketch.Wall(Thick);
        return new(sketch, (0, sketch.Wide), west - Thick - 1);
    }

    /// <summary>
    /// A shed with a cart in it, and a tunnel that goes down from there as steeply as track can, with a level stretch here and
    /// there and a store above each of those. At the bottom of it is what they were digging for.
    /// </summary>
    private static Drawing Mine(Dice dice)
    {
        const int shed = 10, slope = 28, clear = 8, level = 22, deep = 126, cavern = 24;
        var (one, two) = (dice.Between(34, 44), dice.Between(36, 48));
        var sketch = new Sketch(WideOf(SiteKind.Mine), -14, deep + 8);
        sketch.Open(Apron - 2, -11, shed - Thick - Apron + 2, 11);
        sketch.Room(shed - Thick, -5, Thick, 5);
        // Up onto the roof, for whoever only wants to get by.
        Climb(sketch, shed - Thick - 1, -11, -1);

        var floors = new int[slope + deep + 2 * level + cavern];
        for (var c = slope; c < floors.Length; c++) floors[c] = floors[c - 1] + (IsLevel(c) ? 0 : 1);
        for (var c = shed; c < floors.Length; c++)
        {
            sketch.Room(c, floors[c] - clear, 1, clear);
            if (c % 7 == 0) sketch.Set(c, floors[c] - clear, Tile.Wood);
            if (c % 28 == 0 && dice.Chance(0.6f)) sketch.Set(c, floors[c] - clear + 2, Tile.Lamp);
        }

        foreach (var from in new[] { slope + one, slope + one + level + two }) Store(from, floors[from] - clear - Thick);

        // The richest there is of anything, in lumps all over the end of it.
        var (west, floor) = (floors.Length - cavern, deep);
        sketch.Room(west, floor - 14, cavern, 18);
        for (var c = west; c < west + cavern; c++)
        {
            for (var r = floor; r < floor + 4; r++) sketch.Set(c, r, dice.Chance(0.55f) ? Vein : Tile.Deepstone);
            var hang = Math.Max(0, dice.Between(-1, 3));
            for (var r = floor - 14; r < floor - 14 + hang; r++) sketch.Set(c, r, dice.Chance(0.6f) ? Vein : Tile.Deepstone);
        }
        for (var r = floor - 13; r < floor; r++)
            for (var c = west + cavern - 1 - dice.Between(1, 4); c < west + cavern; c++) sketch.Set(c, r, dice.Chance(0.6f) ? Vein : Tile.Deepstone);
        for (var n = 0; n < 3; n++) sketch.Set(west + 6 + 5 * n, floor - 15, Tile.LooseStone);
        sketch.Set(west + 12, floor, Tile.FireVent);
        sketch.Set(west + 14, floor, Tile.FireVent);
        sketch.Chest(west + 17, floor - 1, 3);
        sketch.Set(west + 3, floor - 9, Tile.Lamp);

        for (var c = shed + 2; c <= west + 8; c++) sketch.Track.Add(new Spot(c, floors[c] - 1));
        sketch.Stops.AddRange([shed + 6, slope + one + 3, slope + one + level + two + 3, west + 4]);
        sketch.Wall(Thick);
        return new(sketch, (0, slope + 4), shed - Thick - 1);

        bool IsLevel(int c) => (c >= slope + one && c < slope + one + level) || (c >= slope + one + level + two && c < slope + one + 2 * level + two) || c >= slope + deep + 2 * level;

        void Store(int from, int under)
        {
            sketch.Room(from + 4, under - 7, 16, 7);
            // Not down as far as the track, or nothing could get past it.
            Climb(sketch, from + 6, under, under + Thick + clear - 3);
            sketch.Fill(from + 10, under, 4, 1, Tile.Spikes);
            sketch.Set(from + 20, under - 2, Tile.DartThrower);
            sketch.Chest(from + 17, under - 1, 2);
        }
    }

    /// <summary>What a mine was dug for. It is only known what that is once it is known where the mine is.</summary>
    internal const Tile Vein = Tile.Crystal;

    /// <summary>
    /// A keep with hardly anything left of it above ground, and under that floor below floor of halls. Each has to be crossed
    /// from one end to the other to come to the way down, and what they were guarding is at the far end of the last. The dark
    /// keeps are built the same way, with more room, more fire, and pillars and trim of obsidian.
    /// </summary>
    private static Drawing Keep(Dice dice, SiteKind kind)
    {
        var isDark = kind != SiteKind.Fortress;
        var (wide, west, across, hall, hallWide, storey, clear, first) = kind switch
        {
            SiteKind.KingdomOfChaos => (148, 8, 132, 44, 32, 13, 10, 4),
            SiteKind.ThroneOfDarkness => (88, 6, 72, 28, 22, 12, 9, 3),
            _ => (92, 8, 76, 34, 24, 11, 9, 3),
        };
        var levels = kind switch
        {
            SiteKind.Fortress => dice.Between(4, 5),
            SiteKind.DemonFortress => dice.Between(5, 6),
            SiteKind.KingdomOfChaos => dice.Between(3, 4),
            _ => dice.Between(2, 3),
        };
        var sketch = new Sketch(wide, -24, first + levels * storey + 3);

        // Whatever still stands of it above the ground.
        foreach (var (from, span) in new[] { (Apron, hall - Thick - Apron), (hall + hallWide + Thick, wide - Apron - hall - hallWide - Thick) })
        {
            sketch.Open(from, -14, span, 14);
            for (var c = from + 2; c < from + span - 2; c += dice.Between(5, 7))
            {
                var tall = dice.Between(1, 4);
                sketch.Fill(c, -tall, 2, tall, dice.Chance(0.5f) ? Tile.OldStone : Tile.OldBrick);
            }
            sketch.Fill(from, 0, span, 1, Tile.OldStone);
        }
        sketch.Room(hall, -9, hallWide, 9);
        sketch.Room(hall - Thick, -5, Thick, 5);
        sketch.Room(hall + hallWide, -5, Thick, 5);
        for (var c = hall - Thick; c < hall + hallWide + Thick; c++)
        {
            var more = dice.Next(c < hall + 4 || c > hall + hallWide - 6 ? 12 : 4);
            sketch.Fill(c, -11 - more, 1, Thick + more, Tile.OldStone);
        }
        sketch.Set(hall + 5, -6, Tile.Lamp);
        if (isDark)
        {
            // Pillars of black glass hang from the roof of the hall, and more light burns there.
            for (var c = hall + 10; c < hall + hallWide - 4; c += 7) sketch.Fill(c, -9, 2, 3, Tile.Obsidian);
            if (hallWide > 24) sketch.Set(hall + hallWide - 7, -6, Tile.Lamp);
        }

        for (var n = 0; n < levels; n++) sketch.Room(west, first + n * storey, across, clear);
        var down = hall + hallWide / 2;
        Climb(sketch, down, 0, first + clear - 1);
        for (var n = 0; n < levels; n++)
        {
            var (ceiling, isLast) = (first + n * storey, n == levels - 1);
            var next = n % 2 == 0 ? west + 3 : west + across - 4;
            if (!isLast) Climb(sketch, next, ceiling + clear, ceiling + storey + clear - 1);
            var walls = new List<int> { west - 1 };
            for (var at = west + dice.Between(13, 17); at < west + across - 13; at += dice.Between(13, 18))
            {
                while (Math.Abs(at - down) < 4 || Math.Abs(at - next) < 4) at++;
                sketch.Fill(at, ceiling, 1, clear - 5, Tile.OldBrick);
                walls.Add(at);
            }
            walls.Add(west + across);
            // On the last of them the end furthest from the way in is where everything is.
            var vault = !isLast ? -1 : down < west + across / 2 ? walls.Count - 2 : 0;
            for (var w = 0; w < walls.Count - 1; w++)
            {
                var (from, span) = (walls[w] + 1, walls[w + 1] - walls[w] - 1);
                if (w == vault) Vault(from, span, ceiling + clear);
                else Furnish(from, span, ceiling, n, isDeadEnd: n == 0 && w == walls.Count - 2, down, next);
            }
            down = next;
        }
        sketch.Wall(Thick);
        return new(sketch, (0, sketch.Wide), hall - Thick - 2);

        // Something to look out for in every room, and further down there are two of them.
        void Furnish(int from, int span, int ceiling, int depth, bool isDeadEnd, int up, int down)
        {
            var (floor, middle) = (ceiling + clear, from + span / 2);
            var (hasLadder, perils) = (Holds(up) || Holds(down), dice.Next(4));
            if (isDeadEnd) sketch.Chest(from + span - 3, floor - 1, 2);
            else if (!hasLadder && dice.Chance(0.35f)) sketch.Chest(from + 2 + dice.Next(3), floor - 1, dice.Between(1, 2));
            if (dice.Chance(0.3f)) sketch.Set(from + 1 + dice.Next(span - 2), ceiling + 2, Tile.Lamp);
            Trap(perils);
            if (depth > 1 && dice.Chance(0.6f)) Trap((perils + 1 + dice.Next(3)) % 4);
            if (isDark && dice.Chance(0.4f)) Trap(dice.Next(4));

            bool Holds(int ladder) => ladder >= from && ladder < from + span;

            // Never right where somebody comes off a ladder.
            bool IsFree(int c) => Math.Abs(c - up) > 3 && Math.Abs(c - down) > 3 && c > from && c < from + span - 1 && sketch[c, floor - 1] is { Tile: Tile.Air };

            void Trap(int what)
            {
                switch (what)
                {
                    case 0:
                        var half = dice.Between(1, 2);
                        for (var c = middle - half; c <= middle + half; c++) if (IsFree(c)) sketch.Set(c, floor, Tile.Spikes);
                        break;
                    case 1:
                        // A stone head that somebody carved, looking both ways.
                        if (!IsFree(middle) || !IsFree(middle + 1)) break;
                        sketch.Fill(middle, floor - 3, 2, 3, Tile.OldBrick);
                        sketch.Fill(middle, floor - 2, 2, 1, Tile.DartThrower);
                        break;
                    case 2:
                        for (var c = middle - 4; c <= middle + 4; c += 4) if (IsFree(c)) sketch.Set(c, floor, Tile.FireVent);
                        break;
                    default:
                        for (var c = middle - 3; c <= middle + 3; c += 3) if (IsFree(c)) sketch.Set(c, ceiling - 1, Tile.LooseStone);
                        break;
                }
            }
        }

        void Vault(int from, int span, int floor)
        {
            var isEast = from > west;
            int At(int n) => isEast ? from + n : from + span - 1 - n;
            sketch.Set(At(1), floor, Tile.FireVent);
            sketch.Set(At(3), floor, Tile.FireVent);
            for (var n = 0; n < 3; n++) sketch.Chest(At(span - 2 - 2 * n), floor - 1, n == 0 ? 2 : 3);
            sketch.Set(At(span - 1), floor - 1, Tile.Gold);
            sketch.Set(At(span - 3), floor - 1, Tile.Gold);
            sketch.Set(At(span - 1), floor - 2, Tile.Gold);
            sketch.Set(At(span - 4), floor - 6, Tile.Lamp);
            // Over the top of all that, at whoever comes for it.
            sketch.Set(At(span), floor - 3, Tile.DartThrower);
            if (isDark)
            {
                sketch.Set(At(0), floor - 1, Tile.Obsidian);
                sketch.Set(At(0), floor - 2, Tile.Obsidian);
                sketch.Set(At(span - 5), floor - 6, Tile.Obsidian);
                if (span > 12) sketch.Set(At(1), floor - 6, Tile.Lamp);
            }
        }
    }

    /// <summary>A gate at each end with archers over it, and between them a hall where the chief sits on top of all that was ever taken.</summary>
    private static Drawing Hold()
    {
        var sketch = new Sketch(WideOf(SiteKind.Hold), -18, 11);
        var at = Apron;
        foreach (var part in new[] { GateTower, Yard, Hall, Yard, GateTower })
        {
            sketch.Draw(at, part, part == Hall ? 8 : 0);
            at += part[0].Length;
        }
        // Only under the ground: up above it is all drawn.
        sketch.Wall(Thick, Tile.Stone, 0);
        return new(sketch, (0, sketch.Wide), 2);
    }

    /// <summary>A ladder from one row to another, through whatever floor is in the way.</summary>
    private static void Climb(Sketch sketch, int x, int from, int to) => sketch.Fill(x, from, 1, to - from + 1, Tile.Ladder);
}
