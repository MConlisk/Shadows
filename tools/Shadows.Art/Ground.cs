namespace Shadows.Art;

/// <summary>
/// The ground, in squares of sixteen pixels, one for every way the eight squares round one can be: solid or open. The packs
/// have a block with a hole in it, and all the rest is put together from pieces of that. It comes out in greys, for each
/// dimension to give its own colours to.
/// </summary>
internal static class Ground
{
    public const int Unit = 16;
    /// <summary>Which of the squares round one are open, going round from the one above.</summary>
    private const int N = 1, NE = 2, E = 4, SE = 8, S = 16, SW = 32, W = 64, NW = 128;
    /// <summary>What is far from any edge, and what is right on one.</summary>
    private const double Inside = 0.4, Outline = 0.17;

    /// <summary>A square of ground for every way round it, and for each of two places across and two down, or what is in it would show as rows.</summary>
    private static Ink Set(Func<int, int, Ink> edges, Func<int, int, double> fill)
    {
        // Sixteen ways to a row, four squares each.
        var all = new Ink(64 * Unit, 16 * Unit);
        for (var open = 0; open < 256; open++)
            for (var phase = 0; phase < 4; phase++)
            {
                var (px, py) = (phase & 1, phase >> 1);
                var pieces = PiecesOf(open).Select(piece => edges(piece, piece is N or S ? px : py)).ToArray();
                all.Put(Ink.Paint(Unit, Unit, (x, y) =>
                {
                    var (light, isEdge) = (fill(px * Unit + x, py * Unit + y), false);
                    foreach (var piece in pieces)
                    {
                        var dot = piece[x, y];
                        if (dot.A == 0) return default;
                        if (dot.Light <= Outline + 0.005) isEdge = true;
                        light = Math.Max(light, dot.Light);
                    }
                    return Dot.Grey(isEdge ? Outline : light);
                }), (open % 16 * 4 + phase) * Unit, open / 16 * Unit);
            }
        return all;
    }

    /// <summary>The edges and corners it takes. Two open sides next to each other are a corner, and only a corner that is open between two that aren't turns inward.</summary>
    private static IEnumerable<int> PiecesOf(int open)
    {
        foreach (var (one, corner, other) in new[] { (N, NE, E), (E, SE, S), (S, SW, W), (W, NW, N) })
        {
            if ((open & one) != 0 && (open & other) != 0) yield return one | other;
            else if ((open & (one | other)) == 0 && (open & corner) != 0) yield return corner;
        }
        foreach (var (side, before, after) in new[] { (N, W, E), (E, N, S), (S, E, W), (W, S, N) })
            if ((open & side) != 0 && (open & (before | after)) == 0) yield return side;
    }

    /// <summary>Earth, and anything as loose as that.</summary>
    public static Ink Soil(Packs packs)
    {
        var (floor, bare) = (Greyed(packs["Floor Tiles1"].Cut(0, 0, 288, 96)), Greyed(packs["Other Tiles1"].Cut(192, 96, 64, 64)));
        return Set((piece, phase) => piece switch
        {
            N => floor.Cut(224 + phase * Unit, 64, Unit, Unit),
            S => floor.Cut(32 + phase * Unit, 80, Unit, Unit),
            W => floor.Cut(0, 32 + phase * Unit, Unit, Unit),
            E => floor.Cut(80, 32 + phase * Unit, Unit, Unit),
            S | W => floor.Cut(0, 80, Unit, Unit),
            S | E => floor.Cut(80, 80, Unit, Unit),
            // The only block with no grass on it is a little smaller than its squares.
            N | W => bare.Cut(0, 2, Unit, Unit),
            N | E => bare.Cut(48, 2, Unit, Unit),
            NW => floor.Cut(256, 64, Unit, Unit),
            NE => floor.Cut(208, 64, Unit, Unit),
            SW => floor.Cut(256, 16, Unit, Unit),
            _ => floor.Cut(208, 16, Unit, Unit),
        }, (x, y) => Inside + Pebble(x, y));

        // A little stone here and there, or it would be as flat as a wall.
        static double Pebble(int x, int y)
        {
            foreach (var (px, py, wide) in new[] { (5, 6, 3), (22, 3, 2), (13, 19, 2), (27, 24, 3), (3, 27, 2), (19, 13, 1), (9, 13, 1), (30, 13, 1) })
                if (y >= py && y < py + 2 && x >= px + (y - py) && x < px + wide) return y == py ? 0.07 : 0.035;
            return (x * 7 + y * 13 + x * y) % 23 == 0 ? -0.035 : 0;
        }
    }

    /// <summary>Rock, which is cobbled all along its edges and faintly all through.</summary>
    public static Ink Rock(Packs packs)
    {
        var tiles = packs["Assets/Tiles"];
        var (block, back) = (Greyed(tiles.Cut(0, 91, 80, 69), 0.42), tiles.Cut(64, 160, 32, 32));
        return Set((piece, phase) => piece switch
        {
            N => block.Cut(16 + phase * Unit, 2, Unit, Unit),
            S => block.Cut(16 + phase * Unit, 53, Unit, Unit),
            W => block.Cut(0, 21 + phase * Unit, Unit, Unit),
            E => block.Cut(64, 21 + phase * Unit, Unit, Unit),
            S | W => block.Cut(0, 53, Unit, Unit),
            S | E => block.Cut(64, 53, Unit, Unit),
            N | W => block.Cut(0, 2, Unit, Unit),
            N | E => block.Cut(64, 2, Unit, Unit),
            // No more than a stone or two in the corner.
            NW => Corner(1, 1),
            NE => Corner(-1, 1),
            SW => Corner(1, -1),
            _ => Corner(-1, -1),
        }, (x, y) => Inside - 0.02 + (back[x, y].Light - 0.17) * 1.1);

        Ink Corner(int right, int down) => Ink.Paint(Unit, Unit, (x, y) =>
        {
            var (dx, dy) = (right > 0 ? x : 15 - x, down > 0 ? y : 15 - y);
            var far = Math.Sqrt((dx - 2.5) * (dx - 2.5) + (dy - 2.5) * (dy - 2.5));
            return Dot.Grey(far < 3.6 ? Math.Clamp(0.62 - (x * 0.02 + y * 0.03) * (right > 0 ? 1 : 0.6) - (far > 2.8 ? 0.14 : 0), 0.3, 0.7) : 0.2);
        });
    }

    /// <summary>What is behind a cave, and doesn't end anywhere.</summary>
    public static Ink Back(Packs packs)
    {
        var back = packs["Assets/Tiles"].Cut(64, 160, 32, 32);
        return back.Map(d => Dot.Grey(0.5 + (d.Light - 0.17) * 2.6));
    }

    /// <summary>What lies over the next square where two sorts of ground meet: ragged, from its western edge, and then from each of the other three.</summary>
    public static Ink Fray()
    {
        int[] deep = [5, 6, 4, 3, 5, 7, 6, 4, 3, 2, 4, 5, 3, 4, 6, 5];
        var all = new Ink(4 * Unit, Unit);
        for (var side = 0; side < 4; side++)
            all.Put(Ink.Paint(Unit, Unit, (x, y) =>
            {
                var (into, along) = side switch { 0 => (x, y), 1 => (y, x), 2 => (15 - x, 15 - y), _ => (15 - y, 15 - x) };
                var ragged = deep[along] + ((into * 5 + along * 3) % 4 == 0 ? 1 : 0);
                return into < ragged ? Dot.Grey(Inside + ((x * 7 + y * 13 + x * y) % 11 == 0 ? 0.05 : 0)) : default;
            }), side * Unit, 0);
        return all;
    }

    /// <summary>
    /// What grows on the ground, or lies on it: eight squares for each side it can end on, or not, and two places across, and
    /// then what hangs over into the square beside it, from the west and from the east.
    /// </summary>
    public static Ink Cover(Packs packs, bool isSnow)
    {
        var floor = packs["Floor Tiles1"];
        var from = isSnow ? 384 : 0;
        var all = new Ink(10 * Unit, Unit);
        for (var n = 0; n < 8; n++)
        {
            var (isWestEnd, isEastEnd, phase) = ((n & 1) != 0, (n & 2) != 0, n >> 2);
            all.Put(Ink.Paint(Unit, Unit, (x, y) => x < 8 ? isWestEnd ? At(x, y) : At(32 + phase * Unit + x, y) : isEastEnd ? At(80 + x, y) : At(32 + phase * Unit + x, y)), n * Unit, 0);
        }
        all.Put(Ink.Paint(Unit, Unit, (x, y) => At(128 + x, 96 + y)), 8 * Unit, 0);
        all.Put(Ink.Paint(Unit, Unit, (x, y) => At(176 + x, 96 + y)), 9 * Unit, 0);
        return all;

        Dot At(int x, int y)
        {
            var dot = floor[x, from + y];
            // Snow is bluer than anything under it. Grass is whatever isn't the same in autumn.
            var isCover = isSnow ? dot.B > dot.R + 12 : dot.From(floor[x, 192 + y]) > 14;
            return !isCover || dot.IsClear ? default : Dot.Grey(isSnow ? 0.12 + dot.Light * 0.9 : Math.Min(1, 0.16 + dot.Light * 1.32));
        }
    }

    /// <summary>Greys that go from the dark of the inside to the brightest stone on the edge.</summary>
    private static Ink Greyed(Ink from, double most = 0.31)
    {
        const double least = 0.115;
        return Ink.Paint(from.Wide, from.Tall, (x, y) =>
        {
            var dot = from[x, y];
            if (dot.IsClear) return default;
            var share = Math.Clamp((dot.Light - least) / (most - least), 0, 1);
            var isEdge = from[x - 1, y].IsClear || from[x + 1, y].IsClear || from[x, y + 1].IsClear || from[x, y - 1].IsClear;
            return Dot.Grey(share < 0.2 && isEdge && x > 0 && y > 0 && x < from.Wide - 1 && y < from.Tall - 1 ? Outline : Inside * 0.9 + (1 - Inside * 0.9) * Math.Pow(share, 0.8));
        });
    }
}
