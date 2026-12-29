using Shadows.Core.Worlds;

namespace Shadows.Core.Generation;

/// <summary>
/// A place being drawn, before it is anywhere. Columns are counted from its western end, and rows from the ground: 0 is the
/// first of the ground itself, less than that is up, and more is down.
///
/// Rooms are hollowed out of nothing, and walls grow round them by themselves (<see cref="Wall"/>). So whatever shape
/// a place comes to, there is no way in that wasn't left on purpose.
/// </summary>
internal sealed class Sketch(int wide, int top, int bottom)
{
    [Flags]
    private enum Mark : byte { None = 0, Drawn = 1, Room = 2, Open = 4 }

    private readonly Tile[] _tiles = new Tile[wide * (bottom - top + 1)];
    private readonly Mark[] _marks = new Mark[wide * (bottom - top + 1)];
    private bool _isMirrored;

    public int Wide => wide;
    public int Top => top;
    public int Bottom => bottom;

    /// <summary>What there is to find in it: where each chest is, and how much is in it, from 0 for hardly anything.</summary>
    public List<(Spot At, int Worth)> Chests { get; } = [];
    /// <summary>Where whoever lives there stands.</summary>
    public List<(Spot At, Post Post)> Posts { get; } = [];
    /// <summary>The ground that track runs over, from one end of it to the other.</summary>
    public List<Spot> Track { get; } = [];
    /// <summary>Which columns of that have a button to call a cart to.</summary>
    public List<int> Stops { get; } = [];

    /// <summary>Hollows out a room, or some more of one.</summary>
    public void Room(int x, int row, int across, int down)
    {
        for (var c = x; c < x + across; c++) for (var r = row; r < row + down; r++) Put(c, r, Tile.Air, Mark.Drawn | Mark.Room);
    }

    /// <summary>Clears some space under the sky. No wall grows there.</summary>
    public void Open(int x, int row, int across, int down)
    {
        for (var c = x; c < x + across; c++) for (var r = row; r < row + down; r++) Put(c, r, Tile.Air, Mark.Drawn | Mark.Open);
    }

    /// <summary>Puts something in a square, which stays part of whatever room it is in.</summary>
    public void Set(int x, int row, Tile tile)
    {
        if (IsIn(x, row)) Put(x, row, tile, _marks[Slot(x, row)] | Mark.Drawn);
    }

    public void Fill(int x, int row, int across, int down, Tile tile)
    {
        for (var c = x; c < x + across; c++) for (var r = row; r < row + down; r++) Set(c, r, tile);
    }

    public void Chest(int x, int row, int worth)
    {
        Set(x, row, Tile.Chest);
        Chests.Add((new Spot(x, row), worth));
    }

    /// <summary>
    /// Draws from a plan with a letter for each square. A blank is whatever is there already, a full stop is inside, and a
    /// comma is outside. A number is a chest, and a, b and c are people. The last row of it is the ground.
    /// </summary>
    /// <param name="under">How many of the rows are under the ground.</param>
    public void Draw(int x, string[] plan, int under = 0)
    {
        if (Array.Exists(plan, row => row.Length != plan[0].Length)) throw new ArgumentException("Every row of a plan is as long as the others.", nameof(plan));
        for (var r = 0; r < plan.Length; r++)
            for (var c = 0; c < plan[r].Length; c++)
                Draw(x + c, r - plan.Length + 1 + under, plan[r][c]);
    }

    private void Draw(int x, int row, char letter)
    {
        if (letter == ' ') return;
        if (letter is >= '0' and <= '3')
        {
            Put(x, row, Tile.Chest, Mark.Drawn | Mark.Room);
            Chests.Add((new Spot(x, row), letter - '0'));
            return;
        }
        if (letter is 'b' or 'c' or 'A' or 'B') Posts.Add((new Spot(x, row), letter switch { 'A' => Post.Archer, 'c' => Post.Chief, _ => Post.Guard }));
        var (tile, mark) = letter switch
        {
            'O' => (Tile.OldStone, Mark.None),
            '%' => (Tile.OldBrick, Mark.None),
            '#' => (Tile.Stone, Mark.None),
            '=' => (Tile.Wood, Mark.None),
            '|' => (Tile.Trunk, Mark.None),
            'I' => (Tile.Trunk, Mark.Room),
            'o' => (Tile.Lamp, Mark.Room),
            '*' => (Tile.Lamp, Mark.None),
            'H' => (Tile.Ladder, Mark.Room),
            '~' => (Tile.Water, Mark.None),
            '^' => (Tile.Spikes, Mark.None),
            '<' => (Tile.DartThrower, Mark.None),
            '!' => (Tile.FireVent, Mark.None),
            'v' => (Tile.LooseStone, Mark.None),
            '.' => (Tile.Air, Mark.Room),
            ',' or 'A' or 'B' => (Tile.Air, Mark.Open),
            'b' or 'c' => (Tile.Air, Mark.Room),
            _ => throw new ArgumentOutOfRangeException(nameof(letter), letter, "No plan has that in it."),
        };
        Put(x, row, tile, mark | Mark.Drawn);
    }

    /// <summary>Has walls grow round every room, so many squares thick, wherever there is nothing drawn yet.</summary>
    /// <param name="from">The first row that any do in.</param>
    public void Wall(int thick, Tile tile = Tile.OldStone, int from = int.MinValue)
    {
        var rooms = Enumerable.Range(0, _marks.Length).Where(n => (_marks[n] & Mark.Room) != 0).ToArray();
        foreach (var n in rooms)
        {
            var (x, row) = (n % wide, n / wide + top);
            for (var c = x - thick; c <= x + thick; c++)
                for (var r = Math.Max(from, row - thick); r <= row + thick; r++)
                    if (IsIn(c, r) && _marks[Slot(c, r)] == Mark.None) Put(c, r, tile, Mark.Drawn);
        }
    }

    /// <summary>Where there is anything of a kind.</summary>
    public IEnumerable<Spot> FindAll(Func<Tile, bool> isWanted) => Enumerable.Range(0, _tiles.Length).Where(n => isWanted(_tiles[n])).Select(n => new Spot(n % wide, n / wide + top));

    /// <summary>Columns of floor there have to be, one way and the other between them.</summary>
    private const int Walkable = 4;

    /// <summary>Everywhere that somebody could stand, on something that won't hurt them, with room for their head and shoulders and to walk up and down a little. So a ledge that nobody could get to doesn't count.</summary>
    /// <param name="margin">Columns at either end that don't count.</param>
    /// <param name="isOutside">The land that was levelled round it counts too.</param>
    public IEnumerable<Spot> FindFloors(int margin, bool isOutside = false)
    {
        for (var row = top + 2; row < bottom; row++)
            for (var x = margin; x < wide - margin; x++)
            {
                if ((_marks[Slot(x, row)] & (Mark.Room | Mark.Open)) == 0 && !(isOutside && row == -1 && _marks[Slot(x, row)] == Mark.None) || _tiles[Slot(x, row)] != Tile.Air) continue;
                // Out of doors the ground is where the land was levelled, and nobody had to draw that.
                if (_marks[Slot(x, row + 1)] == Mark.None ? row != -1 : !_tiles[Slot(x, row + 1)].IsSolid() || _tiles[Slot(x, row + 1)].IsTrap()) continue;
                var isClear = true;
                for (var c = x - 1; c <= x + 1; c++) for (var r = row - 2; r <= row; r++) isClear &= _marks[Slot(c, r)] == Mark.None ? r < 0 : _tiles[Slot(c, r)] == Tile.Air;
                if (isClear && Run(x, row, -1) + Run(x, row, 1) >= Walkable) yield return new Spot(x, row);
            }

        // How far there is to go one way, up or down no more than a step at a time.
        int Run(int x, int row, int way)
        {
            for (var far = 0; far < Walkable; far++)
            {
                x += way;
                var next = IsFloor(x, row) ? row : IsFloor(x, row + 1) ? row + 1 : IsFloor(x, row - 1) ? row - 1 : int.MinValue;
                if (next == int.MinValue) return far;
                row = next;
            }
            return Walkable;
        }

        bool IsFloor(int x, int row) => IsIn(x, row - 1) && IsIn(x, row + 1) && IsFree(x, row) && IsFree(x, row - 1) && !IsFree(x, row + 1);
        bool IsFree(int x, int row) => _marks[Slot(x, row)] == Mark.None ? row < 0 : !_tiles[Slot(x, row)].IsSolid();
    }

    /// <summary>Has it all the other way round, west for east.</summary>
    public void Mirror() => _isMirrored = true;

    /// <summary>What is drawn at a square, if anything is, and whether that is indoors.</summary>
    public (Tile Tile, bool IsRoom)? this[int x, int row] =>
        IsIn(x, row) && Slot(Turned(x), row) is var n && _marks[n] != Mark.None ? (_tiles[n], (_marks[n] & Mark.Room) != 0) : null;

    /// <summary>A column of the drawing where it is once that has been turned round, if it has.</summary>
    public int Turned(int x) => _isMirrored ? wide - 1 - x : x;

    private void Put(int x, int row, Tile tile, Mark mark)
    {
        if (IsIn(x, row)) (_tiles[Slot(x, row)], _marks[Slot(x, row)]) = (tile, mark);
    }

    private bool IsIn(int x, int row) => x >= 0 && x < wide && row >= top && row <= bottom;

    private int Slot(int x, int row) => (row - top) * wide + x;
}

/// <summary>What somebody does at the place where they stand.</summary>
public enum Post : byte
{
    Guard, Archer, Chief,
    /// <summary>Whoever once lived in a ruin, up on their feet again now that the corruption has it.</summary>
    Skeleton,
    /// <summary>What was left of one of them besides the bones.</summary>
    Ghast,
}
