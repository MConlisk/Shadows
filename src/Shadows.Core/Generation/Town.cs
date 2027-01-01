using Shadows.Core.Dimensions;
using Shadows.Core.Worlds;

namespace Shadows.Core.Generation;

/// <summary>What there is between the two gates.</summary>
public enum Quarter : byte { Square, Lodge, Lamphouse, Storehouse }

/// <summary>What a villager deals in.</summary>
public enum Trade : byte
{
    /// <summary>Beasts that want thinning out.</summary>
    Hunting,
    /// <summary>Things that want fetching.</summary>
    Gathering,
    /// <summary>Advice for travellers.</summary>
    Lore,
    /// <summary>Insuring what somebody builds against whatever becomes of it.</summary>
    Insurance,
}

/// <summary>Someone who lives in the town and never leaves it.</summary>
public sealed record Villager(string Name, string Calling, Trade Trade, int X, int Row);

/// <summary>
/// The town in the dimension where everyone starts. It is part of the land and not something somebody built, so it is
/// never saved or sent anywhere, it can be redrawn in a later version of the game, and it can't be broken.
///
/// It does cast echoes like any other building, so the dimensions around it hold its empty copies, then caves, then a
/// long low hill. Whoever comes home through shadow sees it coming.
/// </summary>
public sealed class Town
{
    /// <summary>Where everyone starts: the top of every dial.</summary>
    public static readonly DimensionId Dimension = DimensionId.Top;

    /// <summary>How near you must stand to talk to someone.</summary>
    public const double EarShot = 5;

    /// <summary>Tree-height above the street, kept clear.</summary>
    private const int Headroom = 40;
    private const int Footing = 7;
    /// <summary>Marks a column whose posts are posts, and grow no leaves.</summary>
    public const byte NoTree = byte.MaxValue;

    // # stone, = wood, . a room, o a lamp in one, I a post in one, * a lamp and | a post outside. A blank in a room is a
    // window. The bottom row of each is the street.
    private static readonly string[] Gate =
    [
        "     =     ",
        "    ===    ",
        "   == ==   ",
        "  == * ==  ",
        "   |   |   ",
        "   |   |   ",
        "   |   |   ",
        "   |   |   ",
        "###########",
    ];

    private static readonly string[] Square =
    [
        "                        ",
        "    *              *    ",
        "    |              |    ",
        "    |              |    ",
        "    |              |    ",
        "    |              |    ",
        "########################",
    ];

    private static readonly string[] Lamphouse =
    [
        "      =       ",
        "     ===      ",
        "    =====     ",
        "   ==...==    ",
        "  ==.....==   ",
        "   I..o..I    ",
        "   I.....I    ",
        "   ###.###    ",
        "   #.....#    ",
        "   #==...#    ",
        "   #.....#    ",
        "   #..o..#    ",
        "   #...==#    ",
        "   #.....#    ",
        "   I.....I    ",
        "   I.....I    ",
        "   I.....I    ",
        "   I.....I    ",
        "##############",
    ];

    private static readonly string[] Storehouse =
    [
        "            ====            ",
        "          ========          ",
        "        ====....====        ",
        "      ====........====      ",
        "    ====............====    ",
        "  ====.....o....o.....====  ",
        "====#..................#====",
        "    #..................#    ",
        "    #======......======#    ",
        "    #..................#    ",
        "    #..o............o..#    ",
        "    #..................#    ",
        "    I..................I    ",
        "    I..................I    ",
        "    I..................I    ",
        "    I..................I    ",
        "############################",
    ];

    private static readonly string[] Lodge =
    [
        "            ==            ",
        "           ====           ",
        "          ==..==          ",
        "         ==....==         ",
        "        ==......==        ",
        "       ==........==       ",
        "      ==..o....o..==      ",
        "     ==............==     ",
        "    ==..............==    ",
        "   ==#======..======#==   ",
        "  == #..............# ==  ",
        "     #...o......o...#     ",
        "     #..............#     ",
        "     I..............I     ",
        "     I..............I     ",
        "     I..............I     ",
        "     I..............I     ",
        "##########################",
    ];
    private static readonly string[][] Street = [Lodge, Square, Lamphouse, Storehouse];
    /// <summary>Paving between one building and the next.</summary>
    private const int Gap = 3;

    private readonly int[] _ground;
    private readonly Dictionary<int, List<(int Row, Tile Tile, bool Room)>> _columns = [];

    private Town(ulong seed, int west, int level, int[] ground)
    {
        (West, Level, _ground) = (west, level, ground);
        var at = west + Apron;
        var starts = new Dictionary<string[], int>();
        // Which stands beside which is different in every world.
        string[][] street = [Gate, .. Street.OrderBy(plan => Noise.Hash(seed, Array.IndexOf(Street, plan), 701)), Gate];
        for (var n = 0; n < street.Length; n++)
        {
            var plan = street[n];
            starts[plan] = at;
            for (var r = 0; r < plan.Length; r++)
                for (var c = 0; c < plan[r].Length; c++)
                    if (Read(plan[r][c]) is { } tile) Put(at + c, level - plan.Length + 1 + r, tile, room: plan[r][c] is '.' or 'o' or 'I');
            at += plan[0].Length;
            if (n < street.Length - 1) for (var gap = 0; gap < Gap; gap++) Put(at++, level, Tile.Stone);
        }

        (Middle, Fronts) = (starts[Square] + Square[0].Length / 2, new Dictionary<Quarter, int> { [Quarter.Square] = starts[Square], [Quarter.Lodge] = starts[Lodge], [Quarter.Lamphouse] = starts[Lamphouse], [Quarter.Storehouse] = starts[Storehouse] });
        Villagers =
        [
            new("Marrow", "huntmaster", Trade.Hunting, starts[Lodge] + 13, level),
            new("Wick", "lamplighter", Trade.Lore, Middle + 3, level),
            new("Tansy", "quartermaster", Trade.Gathering, starts[Storehouse] + 14, level),
            new("Ledger", "insurance agent", Trade.Insurance, Middle - 5, level),
        ];
        var half = ground.Length / 2;
        Plot = new Claim("", Dimension, Land.Around(west + half), level, half, ground.Length - 1 - half) { IsCommon = true };
    }

    /// <summary>The first column of the town's land, and the row of its street.</summary>
    public int West { get; }
    public int Level { get; }
    public int Wide => _ground.Length;
    /// <summary>The middle of the square, where newcomers arrive.</summary>
    public int Middle { get; }
    public IReadOnlyList<Villager> Villagers { get; }
    /// <summary>The first column of each of its buildings.</summary>
    public IReadOnlyDictionary<Quarter, int> Fronts { get; }
    public Claim Plot { get; }

    /// <summary>Everything standing in it.</summary>
    internal IEnumerable<(int X, int Row, Tile Tile)> Squares => _columns.SelectMany(c => c.Value.Select(s => (Land.Around(c.Key), s.Row, s.Tile)));

    /// <summary>Columns at each end that slope down or up to meet the land outside.</summary>
    private const int Apron = 8;
    private static int Length => Street.Sum(p => p[0].Length) + 2 * Gate[0].Length + Gap * (Street.Length + 1) + 2 * Apron;

    /// <summary>How far past its gates no beast comes, so that somebody with nothing but bare hands can cut wood in peace.</summary>
    public const int Outskirts = 80;

    public bool Covers(DimensionId id, int x) => id == Dimension && IsNear(x, 0);

    /// <summary>Whether a place is in the town or so close to it that beasts keep away.</summary>
    public bool Keeps(DimensionId id, int x) => id == Dimension && IsNear(x, Outskirts);

    public bool IsNear(int x, int within) => Land.Around(x - West + within) < Wide + 2 * within;

    public int GroundAt(int x) => _ground[Land.Around(x - West)];

    /// <summary>Whoever is close enough to talk to.</summary>
    public Villager? Beside(DimensionId id, double x, double feet) =>
        id != Dimension ? null : Villagers.Where(v => Math.Abs(Land.Between(v.X + 0.5, x)) <= EarShot && Math.Abs(v.Row - feet) <= EarShot).MinBy(v => Math.Abs(Land.Between(v.X + 0.5, x)));

    /// <summary>Levels a freshly made column and builds the town on it.</summary>
    internal void Lay(Column column)
    {
        var ground = GroundAt(column.X);
        for (var row = Math.Min(ground, column.Surface) - Headroom; row < ground; row++) column.Set(row, Tile.Air);
        for (var row = ground; row < Math.Max(ground, column.Surface) + Footing; row++)
            if (row < ground + Footing || column[row].IsOpen()) column.Set(row, row == ground ? Tile.Turf : row < ground + Footing - 2 ? Tile.Dirt : Tile.Stone);
        (column.Surface, column.TreeKind) = (ground, NoTree);
        if (!_columns.TryGetValue(West + Land.Around(column.X - West), out var pieces)) return;
        foreach (var (row, tile, room) in pieces)
        {
            column.Set(row, tile);
            if (room) column.SetIndoors(row);
        }
    }

    /// <summary>Picks the most level stretch of dry land there is and builds there. It has to be a good deal more level to be anywhere but on a meadow.</summary>
    internal static Town Found(Land land)
    {
        var survey = land.Survey(Dimension);
        var rows = Enumerable.Range(0, Land.Width).Select(x => land.SurfaceRow(survey, x)).ToArray();
        int At(int x) => rows[Land.Around(x)];
        var dry = (int)survey.SeaRow - 3;
        var (best, west) = (int.MaxValue, 0);
        for (var x = 0; x < Land.Width; x++)
        {
            var (high, low) = (int.MaxValue, int.MinValue);
            var worse = 0;
            for (var n = 0; n < Length; n++)
            {
                (high, low) = (Math.Min(high, At(x + n)), Math.Max(low, At(x + n)));
                if (n % (Length / 4) == 0 && Land.GroundAt(survey, x + n).Biome != Biome.Meadow) worse += 6;
                if (low - high + worse >= best) break;
            }
            if (low - high + worse < best && low < dry) (best, west) = (low - high + worse, x);
        }

        var inside = Enumerable.Range(west + Apron, Length - 2 * Apron).Select(At).Order().ToArray();
        var level = inside[inside.Length / 2];
        var ground = Enumerable.Repeat(level, Length).ToArray();
        for (var n = 0; n < Apron; n++)
        {
            var share = (n + 1) / (Apron + 1f);
            ground[n] = (int)MathF.Round(At(west - 1) + (level - At(west - 1)) * share);
            ground[Length - 1 - n] = (int)MathF.Round(At(west + Length) + (level - At(west + Length)) * share);
        }
        return new Town(land.Seed, west, level, ground);
    }

    private void Put(int x, int row, Tile tile, bool room = false)
    {
        if (!_columns.TryGetValue(x, out var column)) _columns[x] = column = [];
        column.Add((row, tile, room));
    }

    private static Tile? Read(char mark) => mark switch
    {
        '#' => Tile.Stone,
        '=' => Tile.Wood,
        '|' or 'I' => Tile.Trunk,
        '*' or 'o' => Tile.Lamp,
        '.' => Tile.Air,
        _ => null,
    };
}
