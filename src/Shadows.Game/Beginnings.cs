using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game;

/// <summary>Worlds that start some other way than in the town, for looking at things. None of them are kept.</summary>
internal static class Beginnings
{
    /// <summary>As much as anyone can carry to begin with, and enough learnt to be able to use and make anything.</summary>
    private static readonly (Item, int)[] Plenty =
    [
        (Tile.WorkBench3, 1), (Tile.BuilderBench2, 1), (Tile.Chest, 2), (Tile.Lamp, 20), (Tile.Ladder, 20), (Tile.Door, 6), (Tile.Wood, 60), (Tile.Stone, 45), (Tile.Coal, 20),
        (Tile.Copper, 12), (Tile.Iron, 6), (Good.Hide, 12), (Good.Shell, 6),
    ];
    private static readonly int Schooled = Character.ExperienceFor(Character.TopLevel);

    // # stone, = wood, . cleared, C the claim stone.
    private static readonly string[] Stronghold =
    [
        "               ==                 ",
        "             ======               ",
        "           ===....===             ",
        "         ===........===           ",
        "  #  #  ==............==  #  #    ",
        "  #######..............#######    ",
        "  #.....#..............#.....#    ",
        "  #.....#..............#.....#    ",
        "  #.....#====......====#.....#    ",
        "  #..........................#    ",
        "  #..........................#    ",
        "  #................C.........#    ",
        "  ########====...====#########    ",
        "  .......#..............#.....    ",
        "  .......#..............#.....    ",
        "  ......................#.....    ",
        "  ..................==..#.....    ",
        "  ..................==..#.....    ",
        " ##############################   ",
        "        #..............#          ",
        "        #..............#          ",
        "        #..............#          ",
        "        ################          ",
    ];

    // # stone, = wood, d dirt, t turf, g glass, H ladder, L lamp, ~ water, . cleared, A a builder's bench, [] a double chest.
    private static readonly string[] Yard =
    [
        "                                                              ",
        "    =====================                                     ",
        "  =========================                                   ",
        "  #..........L.......L....#                                   ",
        "  g.......................g....................               ",
        "  g.......................g....................               ",
        "  #.......................#....................               ",
        "..#...........A...[]......#....................               ",
        "..#===...=================#....................               ",
        "..#.......................#....................               ",
        "..g.......................#....................               ",
        "..g.............L..............................               ",
        "..#.................................L..........               ",
        "..#............................................               ",
        "..#............................................               ",
        "  ####...#######...########.......ttttttttttttt               ",
        "  ####...########.H#########......#dddddddddddd               ",
        "  ####...########.H#########~~~~~~#dddddddddddd               ",
        "  ####...########.H#########~~~~~~#dddddddddddd               ",
        "  ####...########.H##################                         ",
        "  #..........L....H..L........L.......L........L.........L.#  ",
        "  #...............H........................................#  ",
        "  #...............H........................................#  ",
        "  #...............H........................................#  ",
        "  #...............H.........................################  ",
        "  ####...###################################################  ",
        "  ##########################################################  ",
    ];

    // What goes on its walls. | and _ track, w wire, b a button, e an eye for anyone and f one for friends, r and o rotators, m and v spinners, all of them wired, and T and U track with wire over it. A comma is a wall put up, W is one with wire on it, B one with a button and G one with a grinder. P is a wind generator, S a solar panel, q a water wheel and F a coal burner, against the wire and not on it.
    private static readonly string[] YardWorks =
    [
        "                 P     S                                      ",
        "                 w     w                                      ",
        "                 w     w                                      ",
        "             wwwwwwwww w                                      ",
        "                       w                                      ",
        "                       w                                      ",
        "          b            w                                      ",
        "          w            w                                      ",
        "       Twww            w                  m                   ",
        "       |               w                  W                   ",
        "       |               w                  W                   ",
        "       |    wwwwwwwwwwww                  W                   ",
        "       |    w       w    f          W     W                   ",
        "       |  b b b     b  b w          B     B                   ",
        "       |  w   w        w wo         W     WWG                 ",
        "       Twww   wwo      w   r        w                         ",
        "       |        w      wwwww        w                         ",
        "       |        w          w        w                         ",
        "       |        w          w  q     w                         ",
        "       |        w          wwwwwwwwww                         ",
        "       |    e   w                                     b       ",
        "       |    w   w        b                            w       ",
        "       |    w   b        w                            w       ",
        "       |  b w            w                  __________U__     ",
        "       | Fw v          __U__________________                  ",
        "       Twww                                                   ",
        "                                                              ",
    ];

    /// <summary>What it takes to build something that moves, and room to carry it.</summary>
    private static readonly (Item, int)[] Parts =
    [
        (Tile.BuilderBench3, 1), (Item.Cutter, 1), (Part.Wire, 60), (Part.BackWall, 40), (Part.WallTrack, 24), (Part.GroundTrack, 24), (Tile.Platform, 6), (Tile.Cart, 6), (Part.WallRotator, 2), (Part.FloorRotator, 2), (Part.WallSpinner, 2), (Part.FloorSpinner, 2),
        (Part.Button, 6), (Part.Detector, 4), (Part.Burner, 1), (Part.WindGenerator, 1), (Part.SolarPanel, 1), (Part.WaterWheel, 1), (Part.Grinder, 1), (Tile.Coal, 20), (Tile.Lamp, 8), (Tile.Ladder, 8), (Tile.Wood, 50), (Tile.Stone, 20), (Tile.Glass, 10), (Tile.Door, 6),
    ];

    /// <summary>The best of everything that helps against the darkness that one person can be able to use, and lamps to get away from it by.</summary>
    private static readonly (Item, int)[] Arms =
    [
        (new Item(Gear.Sword, Grade.EnhancedUmbrite), 1), (new Item(Gear.Spear, Grade.EnhancedCrystal), 1), (new Item(Gear.Helm, Grade.EnhancedCrystal), 1), (new Item(Gear.Mail, Grade.EnhancedCrystal), 1), (new Item(Gear.Boots, Grade.EnhancedCrystal), 1),
        (Tile.Lamp, 20), (Tile.Stone, 60), (Tile.Wood, 40), (Tile.Ladder, 20),
    ];
    private static readonly AttributeKind[] Trained =
        [.. Enumerable.Repeat(AttributeKind.Strength, 9), .. Enumerable.Repeat(AttributeKind.Toughness, 9), .. Enumerable.Repeat(AttributeKind.Agility, 10)];

    /// <summary>
    /// Near the heart of the darkness, with everything it takes to fight it. The corruption is most of the way to the town,
    /// so that there is some of it to see being driven back.
    /// </summary>
    public static Realm Dark(Mode mode)
    {
        var root = new Realm(mode: mode).Lands.Blight.Root;
        return new Realm(mode: mode) { Arrivals = (DimensionId.Bottom, root - 60), Gifts = Arms, Schooling = Schooled, Calling = CharacterClass.Fighter, Practice = Trained, Corruption = 72 };
    }

    /// <summary>Somewhere in particular, with plenty to build with.</summary>
    public static Realm At(DimensionId start, int x, Mode mode) => new(mode: mode) { Arrivals = (start, x), Gifts = Plenty, Schooling = Schooled };

    /// <summary>A stronghold somebody else has built and claimed, seen from some clicks away along one dial.</summary>
    public static Realm Example(DimensionId home, int clicks, Mode mode)
    {
        var (edits, claims) = (new EditBook(), new ClaimBook());
        var lands = new Lands(new Land(Realm.Universe), edits, claims);
        var (x, floor) = Flattest(lands, home, Stronghold[0].Length);
        var stone = Settle(lands, home, x, floor);
        claims.Place("Birch", home, stone.X, stone.Row);
        return new Realm(edits: edits, claims: claims, mode: mode) { Arrivals = (home.Turn(Dial.Grass, clicks), x - 9), Gifts = Plenty, Schooling = Schooled };
    }

    /// <summary>Builds a stronghold, and says where the claim stone in it is.</summary>
    private static Spot Settle(Lands lands, DimensionId home, int x, int floor)
    {
        var stone = default(Spot);
        var level = Array.FindIndex(Stronghold, row => row.StartsWith(" ####", StringComparison.Ordinal));
        for (var r = 0; r < Stronghold.Length; r++)
            for (var c = 0; c < Stronghold[0].Length; c++)
            {
                var (column, row) = (x + c, floor + r - level);
                var tile = Stronghold[r][c] switch { '#' => Tile.Stone, '=' => Tile.Wood, 'C' => Tile.ClaimStone, _ => Tile.Air };
                if (Stronghold[r][c] == ' ') continue;
                if (tile == Tile.ClaimStone) stone = new Spot(column, row);
                lands.Change(home, column, row, tile);
            }
        return stone;
    }

    /// <summary>
    /// A house with everything in it that a builder can make move: an elevator, a drawbridge, a gate that knows its friends, a
    /// hatch, a cart, a revolving door, and a windmill with a grinder to turn. There is one of every kind of generator to run
    /// it all. Nobody has claimed it, so it does as anybody says.
    /// </summary>
    public static Realm Works(DimensionId home, Mode mode)
    {
        // As high as the highest of the ground, or there would have to be a pit dug to put it in.
        var (x, floor) = Flattest(new Lands(new Land(Realm.Universe), new EditBook(), new ClaimBook()), home, Yard[0].Length, highest: true);
        var realm = new Realm(mode: mode) { Arrivals = (home, x + 40), Gifts = Parts, Schooling = Schooled, Calling = CharacterClass.Builder };
        var lands = realm.Lands;
        var level = Array.FindIndex(Yard, row => row.Contains('t'));
        foreach (var (at, c) in Squares(Yard))
            lands.Change(home, at.X, at.Row, c switch
            {
                '#' => Tile.Stone, '=' => Tile.Wood, 'd' => Tile.Dirt, 't' => Tile.Turf, 'g' => Tile.Glass, 'H' => Tile.Ladder, 'L' => Tile.Lamp, '~' => Tile.Water,
                'A' => Tile.BuilderBench3, '[' => Tile.ChestWest, ']' => Tile.ChestEast, _ => Tile.Air,
            });
        foreach (var (at, c) in Squares(YardWorks))
            lands.Fit(home, at.X, at.Row, Fitting.Of(c switch
            {
                '|' or 'T' => Part.WallTrack, '_' or 'U' => Part.GroundTrack, 'b' or 'B' => Part.Button, 'e' => Part.Detector, 'f' => Part.FriendDetector, 'r' => Part.WallRotator, 'o' => Part.FloorRotator, 'm' => Part.WallSpinner, 'v' => Part.FloorSpinner, 'G' => Part.Grinder,
                'P' => Part.WindGenerator, 'S' => Part.SolarPanel, 'q' => Part.WaterWheel, 'F' => Part.Burner, _ => Part.None,
            }, hasWire: c is not ('|' or '_' or ',' or 'P' or 'S' or 'q' or 'F'), hasWall: c is ',' or 'W' or 'B' or 'G' or 'r' or 'm'));

        Set(MachineKind.Platform, 'T', 1, [(0, 0, Tile.Platform), (-1, 0, Tile.Platform), (1, 0, Tile.Platform), (-1, -1, Tile.Lamp)]);
        Set(MachineKind.Cart, 'U', 1, [(0, 0, Tile.Cart), (-1, 0, Tile.Cart), (1, 0, Tile.Cart), (-1, -1, Tile.Chest), (1, -1, Tile.Lamp)]);
        Set(MachineKind.Bridge, 'r', 0, [.. Enumerable.Range(0, 7).Select(n => (n, 0, Tile.Wood))]);
        Set(MachineKind.Gate, 'o', 0, [.. Enumerable.Range(1, 3).Select(n => (0, -n, Tile.Wood))], isUpright: true);
        Set(MachineKind.Gate, 'o', 1, [(1, 0, Tile.Wood), (2, 0, Tile.Wood)]);
        // Four straight arms with panes between them, the same whichever way round it stops.
        Set(MachineKind.Wheel, 'm', 0, [.. from dx in Enumerable.Range(-3, 7) from dy in Enumerable.Range(-3, 7) where Math.Abs(dx) + Math.Abs(dy) <= 3 select (dx, dy, dx == 0 || dy == 0 ? Tile.Wood : Tile.Glass)]);
        Set(MachineKind.Vane, 'v', 0, [.. from up in Enumerable.Range(1, 3) from dx in new[] { -1, 0, 1 } select (dx, -up, dx == 0 ? Tile.Wood : Tile.Glass)], isUpright: true);
        realm.Stock(home, Marked('F'), Tile.Coal, 10);
        realm.Stock(home, Marked('U', 1), Tile.Coal, 10);
        realm.Stock(home, Marked('G'), Tile.Stone, 60);
        realm.Stock(home, Marked('G'), Tile.Deepstone, 20);
        return realm;

        Spot Marked(char c, int nth = 0) => Squares(YardWorks).Where(s => s.C == c).ElementAt(nth).At;

        IEnumerable<(Spot At, char C)> Squares(string[] plan) =>
            from row in Enumerable.Range(0, plan.Length) from c in Enumerable.Range(0, plan[row].Length) where plan[row][c] != ' ' select (new Spot(x + c, floor - level + row), plan[row][c]);

        void Set(MachineKind kind, char on, int nth, (int Dx, int Dy, Tile Tile)[] pieces, bool isUpright = false) =>
            lands.Build(kind, home, Marked(on, nth), [.. pieces.Select(p => ((p.Dx, p.Dy), p.Tile))], isUpright);
    }

    /// <summary>How far the corruption reaches, for a scene that is to have any of it: about half way to the town.</summary>
    private const double Overrun = 52;
    /// <summary>A dimension that is about where its edge is by then.</summary>
    private static readonly DimensionId Edge = Enum.GetValues<Dial>().Aggregate(DimensionId.Bottom, (id, dial) => id.Turn(dial, 5));

    /// <summary>Whether it would do for a scene like that. The corruption has it, and the ore there, but only just: anyone can stand being there for a while.</summary>
    private static bool IsOverrun(Lands lands, Site site) => lands.Blight.HarmAt(site.Dimension, site.Middle) is > 0 and < 0.25 && lands.Blight.Has(site.Dimension, Dial.Ore, site.Middle);

    /// <summary>Some site, and the corruption has got to it if that is what is wanted.</summary>
    private static Site Pick(Lands lands, bool isCorrupted, Func<Site, bool> isWanted, int what, bool isUnder = false)
    {
        if (isUnder)
        {
            // The keeps under the bottom fold are near the heart of the darkness, and not the town.
            return lands.Sites.In(DimensionId.Bottom).FirstOrDefault(isWanted)
                ?? lands.Sites.Somewhere(DimensionId.Bottom, 0, 3, isWanted, what)
                ?? throw new InvalidOperationException("There is nothing like that anywhere near.");
        }
        return (isCorrupted ? Enumerable.Range(0, 30).Select(n => lands.Sites.Somewhere(Edge, 2, 24, s => isWanted(s) && IsOverrun(lands, s), what + 20 * n)).FirstOrDefault(s => s is not null) : lands.Sites.Somewhere(Town.Dimension, 5, 14, isWanted, what))
            ?? throw new InvalidOperationException("There is nothing like that anywhere near.");
    }

    /// <summary>Outside a ruin of some kind, or a hold of bandits, armed for whatever is in it.</summary>
    /// <param name="isCorrupted">The corruption has got to it, and whoever is in there.</param>
    public static Realm Ruin(SiteKind kind, Mode mode, bool isCorrupted = false)
    {
        var corruption = isCorrupted ? Overrun : 0;
        var isUnder = kind is SiteKind.DemonFortress or SiteKind.KingdomOfChaos or SiteKind.ThroneOfDarkness;
        var site = Pick(new Realm(mode: mode) { Corruption = corruption }.Lands, isCorrupted, s => s.Kind == kind, (int)kind, isUnder);
        // Out in the open, on whichever side of it the door is, or on the island under the bottom fold.
        var x = site.IsUnder ? site.Door : Land.Between(site.Middle, site.Door) < 0 ? site.First - (site.IsHold ? 24 : 6) : site.First + site.Wide + 5;
        return new Realm(mode: mode) { Arrivals = (site.Dimension, x), ArrivalRow = site.IsUnder ? site.Level : null, Corruption = corruption, Gifts = Arms, Schooling = Schooled, Calling = CharacterClass.Fighter, Practice = Trained };
    }

    /// <summary>At home in a stronghold of their own that has bandits for neighbours, who are about to come and see what there is to take.</summary>
    /// <param name="isCorrupted">The corruption has got into them, and into the land all of them live in.</param>
    public static Realm Raided(string name, Mode mode, bool isCorrupted = false)
    {
        var (edits, claims) = (new EditBook(), new ClaimBook());
        var lands = new Lands(new Land(Realm.Universe), edits, claims);
        var corruption = isCorrupted ? Overrun : 0;
        var hold = Pick(new Realm(mode: mode) { Corruption = corruption }.Lands, isCorrupted, s => s.IsHold, 0);
        var id = hold.Dimension;
        var (x, floor) = Flattest(lands, id, Stronghold[0].Length);
        var stone = Settle(lands, id, x, floor);
        var realm = new Realm(edits: edits, claims: claims, mode: mode) { Arrivals = (id, stone.X - 3), Homestead = stone, Corruption = corruption, Gifts = Arms, Schooling = Schooled, Calling = CharacterClass.Fighter, Practice = Trained };
        lands.Change(id, stone.X + 4, stone.Row, Tile.Chest);
        realm.Stock(id, new Spot(stone.X + 4, stone.Row), Tile.Gold, 24);
        realm.Stock(id, new Spot(stone.X + 4, stone.Row), Tile.Iron, 40);
        realm.ExpectRaid(name, 9);
        return realm;
    }

    /// <summary>What it takes to mend the whole of it from as far gone as anything can be.</summary>
    private static readonly (Item, int)[] Makings = [(Tile.Wood, 90), (Tile.Stone, 90), (Tile.Lamp, 10), (new Item(Gear.Pick, Grade.Iron), 1), (new Item(Gear.Shovel, Grade.Iron), 1), (new Item(Gear.Axe, Grade.Iron), 1)];

    /// <summary>At their claim stone, in what the darkness has left of their stronghold after some rounds, with what it takes to mend it.</summary>
    /// <param name="isFalling">The town is about to be lost once more.</param>
    public static Realm Worn(int rounds, Mode mode, bool isFalling = false)
    {
        var (edits, claims) = (new EditBook(), new ClaimBook());
        var lands = new Lands(new Land(Realm.Universe), edits, claims);
        var (x, floor) = Flattest(lands, Edge, Stronghold[0].Length);
        var stone = Settle(lands, Edge, x, floor);
        foreach (var (across, up) in new[] { (-14, 5), (-9, 2), (-6, 7), (0, 7), (7, 5) }) lands.Change(Edge, stone.X + across, stone.Row - up, Tile.Lamp);
        lands.Change(Edge, stone.X + 4, stone.Row, Tile.Chest);
        return new Realm(edits: edits, claims: claims, mode: mode)
        {
            Arrivals = (Edge, stone.X - 2), Homestead = stone, Gifts = Makings, Schooling = Schooled, Calling = CharacterClass.Builder, Practice = Trained,
            Lost = rounds, Corruption = isFalling ? Blight.Most - 0.013 : 0,
        };
    }

    /// <summary>Where there is most room to build without moving a hill, well away from anything that was there already, and how high the ground is there.</summary>
    private static (int X, int Floor) Flattest(Lands lands, DimensionId home, int wide, bool highest = false)
    {
        var x = Enumerable.Range(60, 3900).Where(at => !lands.Town.IsNear(at, 100) && !lands.Sites.In(home).Any(s => !s.IsUnder && s.IsNear(at + wide / 2, wide / 2 + 120))).MinBy(at => Enumerable.Range(at - 14, wide + 28).Max(c => lands.At(home, c).Surface) - Enumerable.Range(at - 14, wide + 28).Min(c => lands.At(home, c).Surface));
        return (x, Enumerable.Range(x, wide).Select(c => lands.At(home, c).Surface).Order().ElementAt(highest ? 0 : wide / 2));
    }
}
