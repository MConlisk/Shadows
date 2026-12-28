using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game;

/// <summary>The ways a world can start.</summary>
internal static class Beginnings
{
    /// <summary>One set of dimensions for everybody, so a combination means the same place to every player.</summary>
    private const ulong Universe = 1;

    private static readonly Tile[] Plenty = [Tile.Dirt, Tile.Sand, Tile.Stone, Tile.Deepstone, Tile.Wood];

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

    public static SavedGame.Loaded New(DimensionId start, int x, bool plenty)
    {
        var (edits, claims) = (new EditBook(), new ClaimBook());
        var lands = new Lands(new Land(Universe), edits, claims);
        return World(edits, claims, lands, start, x, plenty);
    }

    /// <summary>A stronghold somebody else has built and claimed, seen from some clicks away along one dial.</summary>
    public static SavedGame.Loaded Example(DimensionId home, int clicks)
    {
        var (edits, claims) = (new EditBook(), new ClaimBook());
        var lands = new Lands(new Land(Universe), edits, claims);
        var wide = Stronghold[0].Length;
        var x = Enumerable.Range(60, 3900).MinBy(at => Enumerable.Range(at - 14, wide + 28).Max(c => lands.At(home, c).Surface) - Enumerable.Range(at - 14, wide + 28).Min(c => lands.At(home, c).Surface));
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
        return World(edits, claims, lands, home.Turn(Dial.Grass, clicks * way), x - 9, plenty: true);
    }

    private static SavedGame.Loaded World(EditBook edits, ClaimBook claims, Lands lands, DimensionId start, int x, bool plenty)
    {
        var journey = new Journey("you", lands, claims, start, x);
        if (plenty) foreach (var tile in Plenty) journey.Pack.Add(tile, 400);
        return new(Universe, edits, claims, lands, journey);
    }
}
