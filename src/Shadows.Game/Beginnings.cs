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

    /// <summary>Somewhere in particular, with plenty to build with.</summary>
    public static Realm At(DimensionId start, int x, Mode mode) => new(mode: mode) { Arrivals = (start, x), Gifts = Plenty, Schooling = Schooled };

    /// <summary>A stronghold somebody else has built and claimed, seen from some clicks away along one dial.</summary>
    public static Realm Example(DimensionId home, int clicks, Mode mode)
    {
        var (edits, claims) = (new EditBook(), new ClaimBook());
        var lands = new Lands(new Land(Realm.Universe), edits, claims);
        var wide = Stronghold[0].Length;
        var x = Enumerable.Range(60, 3900).Where(at => !lands.Town.IsNear(at, 100)).MinBy(at => Enumerable.Range(at - 14, wide + 28).Max(c => lands.At(home, c).Surface) - Enumerable.Range(at - 14, wide + 28).Min(c => lands.At(home, c).Surface));
        var floor = Enumerable.Range(x, wide).Select(c => lands.At(home, c).Surface).Order().ElementAt(wide / 2);
        var level = Array.FindIndex(Stronghold, row => row.StartsWith(" ####", StringComparison.Ordinal));
        for (var r = 0; r < Stronghold.Length; r++)
            for (var c = 0; c < wide; c++)
            {
                var (column, row) = (x + c, floor + r - level);
                var tile = Stronghold[r][c] switch { '#' => Tile.Stone, '=' => Tile.Wood, 'C' => Tile.ClaimStone, _ => Tile.Air };
                if (Stronghold[r][c] == ' ') continue;
                if (tile == Tile.ClaimStone) claims.Place("Birch", home, column, row);
                lands.Change(home, column, row, tile);
            }
        var way = home[Dial.Grass] + clicks < DimensionId.Notches ? 1 : -1;
        return new Realm(edits: edits, claims: claims, mode: mode) { Arrivals = (home.Turn(Dial.Grass, clicks * way), x - 9), Gifts = Plenty, Schooling = Schooled };
    }
}
