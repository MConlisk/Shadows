using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

/// <summary>
/// One thing somebody built, and how it shows in the dimensions around it.
///
/// Nobody ever stores an echo. A column of land is made fresh from its combination, and while it is being made each
/// building near enough in shadow lays its own worn copy over it. How worn depends on how far off it is:
///
/// 1 click: the building itself. 2: a cave in a mound, with some of the woodwork left. 3: a smaller cave, all stone.
/// 4: the mound alone. 5: nothing.
///
/// So an echo costs nothing to keep, is the same for everyone, and changes the moment the building does.
///
/// A building can go the same way where it stands. Its <see cref="Decay"/> is its level at home, and every echo shows
/// the same shape at <see cref="Decay"/> plus how many clicks away it is.
/// </summary>
internal sealed class Building
{
    /// <summary>Fewer squares than this isn't a building, so a step to climb on leaves no hills behind it.</summary>
    public const int Fewest = 8;
    /// <summary>The highest hill an echo can raise, and so how far past the walls one can spread.</summary>
    public const int Skirt = 26;

    /// <summary>Squares round the walls that still count as part of the building.</summary>
    private const int Rim = 3;
    /// <summary>Squares to a side of the coarse grid used to tell which pieces belong together.</summary>
    private const int Coarse = 4;
    private const int Nowhere = int.MaxValue;
    private const ulong Weather = 0xEC40;

    private enum Hollow : byte
    {
        No,
        /// <summary>Open where the echo raised earth, but never cut into the land that was there.</summary>
        ThroughEcho,
        Always,
    }

    private readonly DimensionId _home;
    private readonly int _west, _top, _wide, _tall;
    private readonly Tile[] _placed;
    private readonly bool[] _cleared, _indoors;
    private readonly Hollow[] _cave, _smallCave;
    private readonly int[] _caveTop, _smallCaveTop;
    private readonly float[] _hill;
    private readonly int[] _ground;
    private readonly int _firstWall, _lastWall;
    private readonly bool _aloft, _buried;
    private readonly Dictionary<DimensionId, int> _settling = [];

    /// <summary>The one record kept of it: shape, decay, and how long it has gone unvisited.</summary>
    internal BuildingState? State { get; private set; }

    /// <summary>How far it has worn down: 1 is worn but still stands, and past that it is its echo.</summary>
    public int Decay => State?.Decay ?? 0;

    /// <summary>Corruption cycles since a player last visited it.</summary>
    public int Stale => State?.Stale ?? 0;

    /// <summary>It has fallen into a cave or mound, and its real squares are gone from the land.</summary>
    public bool IsFallen => State is { Decay: >= 2 };

    /// <summary>The column it is judged by, for whose it is and what has got to it.</summary>
    public int Middle => Land.Around(_west + (_firstWall + _lastWall) / 2);

    /// <summary>Its first square, from the top and then from the west. No other building has that one, so it does for a name.</summary>
    public Spot Corner
    {
        get
        {
            for (var n = 0; n < _placed.Length; n++) if (_placed[n] != Tile.Air) return SpotOf(n);
            throw new InvalidOperationException("A building has no pieces.");
        }
    }

    /// <summary>Everything in it that holds it together, from the top down.</summary>
    public IEnumerable<(Spot At, Tile Tile)> Placed
    {
        get
        {
            for (var n = 0; n < _placed.Length; n++) if (_placed[n] != Tile.Air) yield return (SpotOf(n), _placed[n]);
        }
    }

    /// <summary>Every other square somebody has changed that is part of it: what is dug out for its rooms, and what stands in them.</summary>
    public IEnumerable<Spot> Rooms
    {
        get
        {
            for (var n = 0; n < _cleared.Length; n++) if (_cleared[n] && _placed[n] == Tile.Air) yield return SpotOf(n);
        }
    }

    /// <summary>Whether a square is between its walls, or right up against them.</summary>
    public bool Holds(Spot at) => Land.Around(at.X - _west) is var c && c >= _firstWall - 1 && c <= _lastWall + 1 && at.Row - _top is var r && r >= Rim - 1 && r <= _tall - Rim;

    /// <summary>Whether one of its own pieces still stands at a square.</summary>
    internal bool HasPiece(Spot at) => Land.Around(at.X - _west) is var c && at.Row - _top is var r && c < _wide && r >= 0 && r < _tall && _placed[At(c, r)] != Tile.Air;

    /// <summary>Whether somebody at a place is at this building, inside it or just outside its walls.</summary>
    internal bool IsNear(double x, double feet, int within = 4)
    {
        var c = Land.Around((int)Math.Floor(x) - _west);
        var r = (int)Math.Floor(feet) - _top;
        return c >= _firstWall - within && c <= _lastWall + within && r >= -within && r < _tall + within;
    }

    private Spot SpotOf(int n) => new(Land.Around(_west + n % _wide), _top + n / _wide);

    /// <summary>What something that no longer stands was like when it did.</summary>
    public static Building Of(BuildingState state, DimensionId id, Func<DimensionId, int, int> surfaceRow)
    {
        // It is all one thing however little of it there is, so all there is to do is unroll it.
        var squares = state.Shape.Squares;
        var start = squares[0].At.X;
        var pieces = squares.Where(s => IsPiece(s.Tile)).Select(s => (start + Land.Between(start, s.At.X), s.At.Row, s.Tile)).ToList();
        var building = new Building(id, pieces, [.. squares.Where(s => !IsPiece(s.Tile)).Select(s => (s.At.X, s.At.Row))], surfaceRow);
        building.Attach(state);
        return building;
    }

    /// <summary>Gives a building its one record.</summary>
    internal void Attach(BuildingState state)
    {
        State = state;
        state.Geometry = this;
    }

    /// <summary>A post holds a building together, though anyone can walk past it.</summary>
    internal static bool IsPiece(Tile tile) => tile.IsSolid() || tile == Tile.Trunk;

    /// <summary>Finds everything built in one dimension: placed squares that touch or nearly touch are one building.</summary>
    public static IReadOnlyList<Building> FindAll(IEnumerable<(int X, int Row, Tile Tile)> squares, DimensionId id, Func<DimensionId, int, int> surfaceRow)
    {
        var cells = new Dictionary<(int X, int Y), List<(int X, int Row, Tile Tile)>>();
        var open = new List<(int X, int Row)>();
        foreach (var (x, row, tile) in squares)
        {
            if (!IsPiece(tile))
            {
                open.Add((x, row));
                continue;
            }
            var key = (x / Coarse, row / Coarse);
            if (!cells.TryGetValue(key, out var cell)) cells[key] = cell = [];
            cell.Add((x, row, tile));
        }

        var found = new List<Building>();
        const int around = Land.Width / Coarse;
        while (cells.Count > 0)
        {
            // Columns are unrolled from wherever the search starts, so a building across the seam of the ring is whole.
            var pieces = new List<(int X, int Row, Tile Tile)>();
            var start = cells.Keys.Min();
            var queue = new Queue<(int Unrolled, int Y)>([start]);
            pieces.AddRange(cells[start]);
            cells.Remove(start);
            while (queue.TryDequeue(out var at))
                for (var dx = -1; dx <= 1; dx++)
                    for (var dy = -1; dy <= 1; dy++)
                    {
                        var (ux, y) = (at.Unrolled + dx, at.Y + dy);
                        var key = ((ux % around + around) % around, y);
                        if (!cells.Remove(key, out var cell)) continue;
                        pieces.AddRange(cell.Select(p => (ux * Coarse + p.X % Coarse, p.Row, p.Tile)));
                        queue.Enqueue((ux, y));
                    }
            if (pieces.Count >= Fewest) found.Add(new Building(id, pieces, open, surfaceRow));
        }
        return found;
    }

    private Building(DimensionId home, List<(int X, int Row, Tile Tile)> pieces, List<(int X, int Row)> open, Func<DimensionId, int, int> surfaceRow)
    {
        _home = home;
        _west = pieces.Min(p => p.X) - Skirt;
        _wide = Math.Min(Land.Width, pieces.Max(p => p.X) + Skirt - _west + 1);
        _top = pieces.Min(p => p.Row) - Rim;
        _tall = pieces.Max(p => p.Row) + Rim - _top + 1;
        (_firstWall, _lastWall) = (Skirt, _wide - Skirt - 1);

        _placed = new Tile[_wide * _tall];
        _cleared = new bool[_wide * _tall];
        _indoors = new bool[_wide * _tall];
        _cave = new Hollow[_wide * _tall];
        _smallCave = new Hollow[_wide * _tall];
        _ground = [.. Enumerable.Range(0, _wide).Select(c => surfaceRow(home, _west + c))];

        var near = new bool[_wide * _tall];
        foreach (var (x, row, tile) in pieces)
        {
            var (c, r) = (x - _west, row - _top);
            if (c >= _wide) continue;
            _placed[At(c, r)] = tile;
            // A door is a way in, wherever it is worn away and wherever it isn't.
            if (tile == Tile.Door) _cleared[At(c, r)] = true;
            for (var y = Math.Max(0, r - Rim); y <= Math.Min(_tall - 1, r + Rim); y++)
                for (var a = Math.Max(0, c - Rim); a <= Math.Min(_wide - 1, c + Rim); a++) near[At(a, y)] = true;
        }
        foreach (var (x, row) in open)
        {
            var (c, r) = (Land.Around(x - _west), row - _top);
            if (c >= _firstWall - Rim && c <= _lastWall + Rim && r >= 0 && r < _tall) _cleared[At(c, r)] = true;
        }

        var headroom = FindIndoors();
        // Digging is only part of a building near its walls or inside it. A mine leaves no echo.
        for (var n = 0; n < _cleared.Length; n++) _cleared[n] &= near[n] || _indoors[n];

        var (highest, lowest) = (new int[_wide], new int[_wide]);
        for (var c = 0; c < _wide; c++)
        {
            (highest[c], lowest[c]) = (Nowhere, -1);
            for (var r = 0; r < _tall; r++)
            {
                if (_placed[At(c, r)] == Tile.Air) continue;
                highest[c] = Math.Min(highest[c], r);
                lowest[c] = r;
            }
        }
        var walls = Enumerable.Range(0, _wide).Where(c => lowest[c] >= 0).ToArray();
        _aloft = walls.All(c => _ground[c] - (_top + lowest[c]) > 10);
        _buried = walls.All(c => _top + highest[c] - _ground[c] > 40);
        _hill = Heap(highest);
        WearIntoCaves(headroom);
        (_caveTop, _smallCaveTop) = (Cover(c => highest[c], 1), Cover(c => FirstRow(_smallCave, c), 2));
    }

    /// <summary>The first column an echo of this can reach, and how many there are.</summary>
    public (int West, int Wide) Span => (_west, _wide);

    public bool Reaches(int x) => Land.Around(x - _west) < _wide;

    /// <summary>Shows this building in a column, with decay equal to its own plus how many clicks away the column is.</summary>
    public void Show(Column column, int distance, Func<DimensionId, int, int> surfaceRow)
    {
        var level = Decay + distance;
        // A building that still stands stays real in its own dimension. At level 1 it only wears marks; from level 2 on it is an echo.
        if (distance == 0 && !IsFallen)
        {
            if (level == 1) MarkWorn(column);
            return;
        }
        if (level is < 1 or > BuildingState.Last) return;
        var c = Land.Around(column.X - _west);
        if (c >= _wide) return;
        switch (level)
        {
            case 1: Copy(column, c, Settle(column.Dimension, surfaceRow)); break;
            case 2: Cave(column, c, Settle(column.Dimension, surfaceRow), _cave, _caveTop, 1f, 0.45f, surfaceRow); break;
            case 3: Cave(column, c, Settle(column.Dimension, surfaceRow), _smallCave, _smallCaveTop, 0.85f, 0, surfaceRow); break;
            case 4: Raise(column, HillTop(column, c, 0.6f, surfaceRow)); break;
        }
    }

    /// <summary>Marks the real squares of a building that still stands as worn.</summary>
    private void MarkWorn(Column column)
    {
        var c = Land.Around(column.X - _west);
        if (c >= _wide) return;
        for (var r = 0; r < _tall; r++)
        {
            var n = At(c, r);
            if (_placed[n] == Tile.Air || BuildingShape.Outlasts(_placed[n])) continue;
            if (column[_top + r] == _placed[n]) column.SetWorn(_top + r);
        }
    }

    /// <summary>Marks what is under the roof in the building's own dimension.</summary>
    public void Shelter(Column column)
    {
        var c = Land.Around(column.X - _west);
        if (c >= _wide) return;
        for (var r = 0; r < _tall; r++) if (_indoors[At(c, r)]) column.SetIndoors(_top + r);
    }

    /// <summary>
    /// Finds the rooms. A stretch of open squares between a ceiling and a floor is a room if, somewhere up it, there is
    /// something to either side. That way a doorway doesn't let the outdoors in, and a porch is not a room.
    /// Returns how tall the room is at each square.
    /// </summary>
    private int[] FindIndoors()
    {
        var (first, last) = (Math.Max(0, _firstWall - Rim), Math.Min(_wide - 1, _lastWall + Rim));
        var walled = new bool[_wide * _tall];
        for (var r = 0; r < _tall; r++)
        {
            var seen = false;
            for (var c = first; c <= last; c++)
            {
                if (IsSolid(c, r)) seen = true;
                else walled[At(c, r)] = seen;
            }
            seen = false;
            for (var c = last; c >= first; c--)
            {
                if (IsSolid(c, r)) seen = true;
                else walled[At(c, r)] &= seen;
            }
        }

        var headroom = new int[_wide * _tall];
        for (var c = first; c <= last; c++)
        {
            var ceiling = -1;
            for (var r = 0; r < _tall; r++)
            {
                if (!IsSolid(c, r)) continue;
                if (ceiling >= 0 && r - ceiling > 1)
                {
                    var room = false;
                    for (var y = ceiling + 1; y < r; y++) room |= walled[At(c, y)];
                    for (var y = ceiling + 1; y < r && room; y++) (_indoors[At(c, y)], headroom[At(c, y)]) = (true, r - ceiling - 1);
                }
                ceiling = r;
            }
        }
        return headroom;
    }

    /// <summary>The hill this would leave: as high as the walls, but no taller than suits its width, with slopes you can walk up.</summary>
    private float[] Heap(int[] highest)
    {
        var hill = new float[_wide];
        if (_aloft) return hill;
        var most = Math.Min(Skirt, 0.7f * (_lastWall - _firstWall + 1) + 2);
        for (var c = 0; c < _wide; c++) if (highest[c] != Nowhere) hill[c] = Math.Clamp(_ground[c] - (_top + highest[c]), 0, most);
        for (var c = 1; c < _wide; c++) hill[c] = Math.Max(hill[c], hill[c - 1] - 1);
        for (var c = _wide - 2; c >= 0; c--) hill[c] = Math.Max(hill[c], hill[c + 1] - 1);
        return [.. Enumerable.Range(0, _wide).Select(c => c < 2 || c >= _wide - 2 ? 0 : (hill[c - 2] + hill[c - 1] + hill[c] + hill[c + 1] + hill[c + 2]) / 5)];
    }

    private void WearIntoCaves(int[] headroom)
    {
        for (var c = _firstWall; c <= _lastWall; c++)
            for (var r = 1; r < _tall - 1; r++)
            {
                var n = At(c, r);
                if (!_indoors[n]) continue;
                var ceiling = !_indoors[At(c, r - 1)];
                // Two clicks away the ceiling is ragged. Three, and rooms have closed in from the sides and above.
                if (!(ceiling && headroom[n] > 3 && Roll(c, r) < 0.4f)) _cave[n] = Hollow.Always;
                var inner = c >= 2 && c < _wide - 2 && _indoors[n - 1] && _indoors[n - 2] && _indoors[n + 1] && _indoors[n + 2];
                if (inner && !(ceiling && headroom[n] > 3)) _smallCave[n] = Hollow.Always;
            }

        // Every way out stays a way out: a cave you can see but not enter is no use to anybody.
        foreach (var way in new[] { -1, 1 })
            for (var c = _firstWall; c <= _lastWall; c++)
                for (var r = _tall - 2; r > 0; r--)
                {
                    if (!IsDoorway(c, r, way)) continue;
                    var foot = r;
                    while (r > 0 && IsDoorway(c, r, way)) r--;
                    var tall = foot - r;
                    Tunnel(_cave, c, foot, Math.Min(tall, 4), way);
                    if (tall >= 3 && ReachInward(c, foot, way)) Tunnel(_smallCave, c, foot, 3, way);
                }
    }

    private bool IsDoorway(int c, int r, int way) => _indoors[At(c, r)] && !_indoors[At(c + way, r)] && !IsSolid(c + way, r);

    /// <summary>From a doorway straight out through whatever earth has gathered in front of it.</summary>
    private void Tunnel(Hollow[] cave, int c, int foot, int tall, int way)
    {
        for (var out_ = c + way; out_ >= 0 && out_ < _wide && IsOpen(At(out_, foot)); out_ += way)
            for (var r = foot; r > foot - tall && r >= 0; r--)
                if (cave[At(out_, r)] == Hollow.No && IsOpen(At(out_, r))) cave[At(out_, r)] = Math.Abs(out_ - c) <= 4 ? Hollow.Always : Hollow.ThroughEcho;
    }

    /// <summary>Joins a doorway to what is left of the room behind it. False if nothing is left.</summary>
    private bool ReachInward(int c, int foot, int way)
    {
        var inside = c;
        while (inside >= 0 && inside < _wide && Math.Abs(inside - c) <= 6 && _smallCave[At(inside, foot)] == Hollow.No) inside -= way;
        if (inside < 0 || inside >= _wide || _smallCave[At(inside, foot)] == Hollow.No) return false;
        for (var a = c; a != inside; a -= way)
            for (var r = foot; r > foot - 3 && r >= 0; r--) if (_indoors[At(a, r)]) _smallCave[At(a, r)] = Hollow.Always;
        return true;
    }

    /// <summary>How high earth must be heaped to roof something over: a little above the highest of it within two columns.</summary>
    private int[] Cover(Func<int, int> highest, int thick)
    {
        var tops = Enumerable.Range(0, _wide).Select(highest).ToArray();
        var cover = Enumerable.Range(0, _wide).Select(c => Highest(tops, c - 2, c + 2)).ToArray();
        // Earth slumps into any gap too narrow to be a valley, or there would be slots of sky between two roofs.
        return [.. Enumerable.Range(0, _wide).Select(c =>
        {
            var top = Math.Min(cover[c], Math.Max(Highest(cover, c - 6, c), Highest(cover, c, c + 6)));
            return top == Nowhere ? Nowhere : _top + top - thick;
        })];

        int Highest(int[] rows, int from, int to)
        {
            var top = Nowhere;
            for (var c = Math.Max(0, from); c <= Math.Min(_wide - 1, to); c++) top = Math.Min(top, rows[c]);
            return top;
        }
    }

    private int FirstRow(Hollow[] cave, int c)
    {
        if (c < _firstWall || c > _lastWall) return Nowhere;
        for (var r = 0; r < _tall; r++) if (cave[At(c, r)] == Hollow.Always) return r;
        return Nowhere;
    }

    /// <summary>
    /// The ground next door is a little higher or lower. The whole building moves up or down by one amount to sit on it,
    /// because moving each column by its own would shear the walls.
    /// </summary>
    private int Settle(DimensionId to, Func<DimensionId, int, int> surfaceRow)
    {
        if (_buried || _aloft) return 0;
        if (_settling.TryGetValue(to, out var settle)) return settle;
        var step = Math.Max(1, (_lastWall - _firstWall) / 16);
        var moves = new List<int>();
        for (var c = _firstWall; c <= _lastWall; c += step) moves.Add(surfaceRow(to, _west + c) - _ground[c]);
        moves.Sort();
        return _settling[to] = moves[moves.Count / 2];
    }

    private void Copy(Column column, int c, int settle)
    {
        var foot = -1;
        for (var r = 0; r < _tall; r++) if (_placed[At(c, r)] != Tile.Air) foot = r;
        if (foot >= 0 && _top + foot <= _ground[c]) Clear(column);

        for (var r = 0; r < _tall; r++)
        {
            var (n, row) = (At(c, r), _top + r + settle);
            if (_placed[n] != Tile.Air) column.SetEcho(row, Worn(_placed[n]));
            if (_placed[n] == Tile.Trunk) column.TreeKind = Town.NoTree;
            else if (_placed[n] == Tile.Air && (_cleared[n] || _indoors[n]) && column[row] != Tile.Air) column.SetEcho(row, Tile.Air);
            if (_indoors[n]) column.SetIndoors(row);
        }
        // Where the ground next door falls away beneath a wall that stood on it, earth fills the gap.
        if (foot < 0 || _ground[c] - (_top + foot) is < 0 or > 2) return;
        for (var row = _top + foot + settle + 1; row < column.Surface; row++) if (column[row].IsOpen()) column.SetEcho(row, Tile.Dirt);
    }

    private void Cave(Column column, int c, int settle, Hollow[] cave, int[] cover, float hill, float woodwork, Func<DimensionId, int, int> surfaceRow)
    {
        if (!_aloft)
        {
            var top = HillTop(column, c, hill, surfaceRow);
            if (cover[c] != Nowhere) top = Math.Min(top, cover[c] + settle);
            Raise(column, top);
        }
        for (var r = 0; r < _tall; r++)
        {
            var (n, row) = (At(c, r), _top + r + settle);
            var roll = Roll(c, r);
            if (!IsOpen(n) && _placed[n].IsSolid())
            {
                if (roll < woodwork) column.SetEcho(row, Worn(_placed[n]));
                else if (row >= column.Surface || _aloft) column.SetEcho(row, Tile.Stone);
            }
            else if (cave[n] == Hollow.Always || (cave[n] == Hollow.ThroughEcho && column.IsEcho(row)))
            {
                if (column[row] != Tile.Air) column.SetEcho(row, Tile.Air);
                if (_indoors[n] && Roll(c / 3, r / 2 + 5000) < woodwork) column.SetIndoors(row);
            }
        }
    }

    /// <summary>
    /// Where the hill's top comes on this column. Steps in the ground and steps in the hill round off separately, which
    /// would leave pits one column wide, so a column lower than both its neighbours is filled to the lower of them.
    /// </summary>
    private int HillTop(Column column, int c, float scale, Func<DimensionId, int, int> surfaceRow)
    {
        if (_hill[c] <= 0) return column.Surface;
        var top = column.Surface - Rise(c);
        return c == 0 || c == _wide - 1 ? top : Math.Min(top, Math.Max(Beside(c - 1), Beside(c + 1)));

        int Rise(int at) => (int)MathF.Round(_hill[at] * scale);
        int Beside(int at) => surfaceRow(column.Dimension, _west + at) - Rise(at);
    }

    /// <summary>Heaps earth on a column up to a row, and stands any tree that grew there on top.</summary>
    private static void Raise(Column column, int top)
    {
        var old = column.Surface;
        if (top >= old || top < 2) return;
        var tree = Clear(column);
        var wet = column[top - 1] == Tile.Water;
        for (var row = top; row < old; row++) column.SetEcho(row, row == top && !wet ? Tile.Turf : row < top + 3 ? Tile.Dirt : Tile.Stone);
        if (column[old] == Tile.Turf) column.SetEcho(old, Tile.Dirt);
        column.Surface = top;
        for (var n = 1; n <= tree && !wet; n++) column.SetEcho(top - n, Tile.Trunk);
    }

    /// <summary>Takes away the tree on a column and says how tall it was.</summary>
    private static int Clear(Column column)
    {
        var tall = 0;
        while (column.Surface - 1 - tall >= 0 && column[column.Surface - 1 - tall] == Tile.Trunk) column.Set(column.Surface - 1 - tall++, Tile.Air);
        return tall;
    }

    /// <summary>A claim is real in one place only. Everywhere else it is a rock.</summary>
    private static Tile Worn(Tile tile) => tile == Tile.ClaimStone ? Tile.Stone : tile;

    /// <summary>What was solid here in the building's own dimension, near enough: its caves are left out.</summary>
    private bool IsSolid(int c, int r) => !IsOpen(At(c, r)) || (!_cleared[At(c, r)] && _top + r >= _ground[c]);

    private bool IsOpen(int n) => _placed[n] is Tile.Air or Tile.Door;

    /// <summary>The same everywhere at one distance, so moving between dimensions the same clicks away doesn't make it flicker.</summary>
    private float Roll(int c, int r) => Noise.Unit(Weather ^ _home.Code, c, r);

    private int At(int c, int r) => r * _wide + c;
}
