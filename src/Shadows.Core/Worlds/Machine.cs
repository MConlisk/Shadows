using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

/// <summary>Stored as a byte: add new ones at the end.</summary>
public enum MachineKind : byte
{
    /// <summary>Runs on wall track, and everything on it goes with it.</summary>
    Platform,
    /// <summary>Runs on track over the ground. Each column of it follows the ground by itself, as a row of trucks does.</summary>
    Cart,
    /// <summary>On a wall rotator: swings a quarter round, flat against the wall, and back.</summary>
    Bridge,
    /// <summary>On a floor rotator: turns edge on, out of the way, and back.</summary>
    Gate,
    /// <summary>On a wall spinner: goes round and round, flat against the wall.</summary>
    Wheel,
    /// <summary>On a floor spinner: goes round and round, edge on twice each time.</summary>
    Vane,
}

/// <summary>Everything about a machine that changes as it runs.</summary>
/// <param name="At">Where it hangs from: the track or the rotator it is on, or the last square of track it passed.</param>
public readonly record struct Motion(Spot At)
{
    /// <summary>Along the track toward its end (1) or its beginning (-1). For a bridge, which way it swings: 1 is clockwise, as everything goes that spins.</summary>
    public int Way { get; init; } = 1;
    /// <summary>How far it is to the next square of track, or how far round, from 0 to 1.</summary>
    public double Progress { get; init; }
    /// <summary>In squares a second.</summary>
    public double Speed { get; init; }
    /// <summary>The square of track it is on its way to.</summary>
    public Spot? Goal { get; init; }
    /// <summary>Turned, or turning, away from how it was built. For what spins, that it is switched on.</summary>
    public bool IsTurned { get; init; }
    /// <summary>Going nowhere. Its blocks fill whole squares, and are as good as any others.</summary>
    public bool IsSettled { get; init; } = true;

    /// <summary>How it is kept: wherever it was, it has stopped.</summary>
    internal Motion Stopped => new(At) { Way = Way, IsTurned = IsTurned, Progress = IsTurned ? 1 : 0 };

    internal bool IsSound =>
        At is { X: >= 0 and < Land.Width, Row: >= 0 and < Column.Height } && Goal is null or { X: >= 0 and < Land.Width, Row: >= 0 and < Column.Height }
        && Way is 1 or -1 && Progress is >= 0 and <= 1 && Speed is >= 0 and <= 100;
}

/// <summary>
/// Blocks that move together. They belong to the machine and are never part of the land, wherever they are, so nothing is
/// ever made or lost by moving them, and a dimension nearby sees no echo of them.
/// </summary>
public sealed class Machine
{
    /// <summary>The most blocks one can carry.</summary>
    public const int Most = 80;
    /// <summary>How far out from the middle of a wheel anything can be. All of the circle it goes round in has to be kept clear.</summary>
    public const int WheelReach = 10;
    /// <summary>The block that anything on track was built on. It goes with the last of the others, or takes them all with it.</summary>
    internal static readonly (int Dx, int Dy) First = (0, 0);

    private static readonly (int Dx, int Dy)[] Steps = [(-1, 0), (1, 0), (0, -1), (0, 1)];

    private readonly Dictionary<(int Dx, int Dy), Tile> _pieces;
    private (int Dx, int Dy)[]? _sweep;
    private (int West, int East)? _reach;

    internal Machine(int number, MachineKind kind, DimensionId dimension, bool isUpright, Motion motion, IEnumerable<((int Dx, int Dy) Off, Tile Tile)> pieces)
    {
        (Number, Kind, Dimension, IsUpright, Motion) = (number, kind, dimension, isUpright, motion);
        _pieces = pieces.ToDictionary(p => p.Off, p => p.Tile);
    }

    /// <summary>What the host calls it.</summary>
    public int Number { get; }
    public MachineKind Kind { get; }
    public DimensionId Dimension { get; }
    /// <summary>A gate that stands on its rotator or hangs from it, and doesn't lie beside it.</summary>
    public bool IsUpright { get; }
    public Motion Motion { get; internal set; }
    /// <summary>Goes up whenever it moves, so a server knows when there is news to send.</summary>
    internal int Changes { get; set; }

    /// <summary>Every block of it, by how far it is from where the machine hangs, as it was built.</summary>
    public IReadOnlyDictionary<(int Dx, int Dy), Tile> Pieces => _pieces;

    public bool IsSettled => Motion.IsSettled;

    public bool RunsOnTrack => Kind is MachineKind.Platform or MachineKind.Cart;

    /// <summary>Goes on turning for as long as it is switched on, and never rests but as it was built.</summary>
    public bool Spins => Kind is MachineKind.Wheel or MachineKind.Vane;

    /// <summary>Turns flat against a wall, with a pin through its first block.</summary>
    public bool IsPinned => Kind is MachineKind.Bridge or MachineKind.Wheel;

    /// <summary>What has to be on the wall or the floor where it hangs.</summary>
    internal static Part PartFor(MachineKind kind) => kind switch
    {
        MachineKind.Platform => Part.WallTrack,
        MachineKind.Cart => Part.GroundTrack,
        MachineKind.Bridge => Part.WallRotator,
        MachineKind.Wheel => Part.WallSpinner,
        MachineKind.Vane => Part.FloorSpinner,
        _ => Part.FloorRotator,
    };

    /// <summary>What a rotator makes of the first block put on it.</summary>
    internal static MachineKind KindOn(Part rotator) => rotator switch
    {
        Part.WallRotator => MachineKind.Bridge,
        Part.FloorRotator => MachineKind.Gate,
        Part.WallSpinner => MachineKind.Wheel,
        Part.FloorSpinner => MachineKind.Vane,
        _ => throw new ArgumentOutOfRangeException(nameof(rotator)),
    };

    /// <summary>Whether it hangs beside a rotator on a floor or a ceiling, and not on one on a wall or on track.</summary>
    private static bool IsHinged(MachineKind kind) => kind is MachineKind.Gate or MachineKind.Vane;

    /// <summary>Whether something of a kind can have a block so far from where it hangs.</summary>
    internal static bool CanReach(MachineKind kind, (int Dx, int Dy) off) =>
        kind == MachineKind.Wheel ? off.Dx * off.Dx + off.Dy * off.Dy <= WheelReach * WheelReach : Math.Abs(off.Dx) <= Most && Math.Abs(off.Dy) <= Most;

    /// <summary>What the first block of one that runs on track has to be, and what widens it.</summary>
    internal Tile Bed => Kind == MachineKind.Cart ? Tile.Cart : Tile.Platform;

    /// <summary>Whether its blocks are in anyone's way. A gate that is open has them edge on.</summary>
    internal bool IsShown => IsSettled && !(Kind == MachineKind.Gate && Motion.IsTurned);

    internal (int West, int East) Reach
    {
        get
        {
            if (!_reach.HasValue) _reach = (_pieces.Keys.Min(p => p.Dx), _pieces.Keys.Max(p => p.Dx));
            return _reach.Value;
        }
    }

    /// <summary>The square a block fills when the machine rests where it now is.</summary>
    public Spot SquareOf((int Dx, int Dy) piece, Layout layout) => SquareOf(piece, layout, Motion.At, Motion.IsTurned ? Motion.Way : 0);

    /// <param name="turn">For a bridge, a quarter one way or the other, or none.</param>
    internal Spot SquareOf((int Dx, int Dy) piece, Layout layout, Spot at, int turn)
    {
        if (Kind == MachineKind.Cart && layout.TrackThrough(at) is { } track && track.PlaceOf(at) + piece.Dx is >= 0 and var n && n < track.Length)
            return new Spot(at.X + piece.Dx, track[n].Row + piece.Dy);
        var (dx, dy) = Kind == MachineKind.Bridge ? Turned(piece, turn) : piece;
        return new Spot(at.X + dx, at.Row + dy);
    }

    /// <summary>Where the top left corner of a block is this moment, for one that runs on track.</summary>
    public (double X, double Row) PlaceOf((int Dx, int Dy) piece, Layout layout) => PlaceOf(piece, layout, Motion);

    internal (double X, double Row) PlaceOf((int Dx, int Dy) piece, Layout layout, Motion motion)
    {
        var from = SquareOf(piece, layout, motion.At, 0);
        if (motion.Progress == 0 || !RunsOnTrack || layout.TrackThrough(motion.At) is not { } track) return (from.X, from.Row);
        var next = track.PlaceOf(motion.At) + motion.Way;
        if (next < 0 || next >= track.Length) return (from.X, from.Row);
        var to = SquareOf(piece, layout, track[next], 0);
        return (from.X + Land.Between(from.X, to.X) * motion.Progress, from.Row + (to.Row - from.Row) * motion.Progress);
    }

    /// <summary>
    /// Every square that something which spins comes through as it goes round, by how far it is from where it hangs: a circle
    /// for a wheel, and for a vane its own squares and what they are on the other side.
    /// </summary>
    internal IEnumerable<(int Dx, int Dy)> Sweep()
    {
        if (_sweep is not null) return _sweep;
        if (Kind != MachineKind.Wheel)
        {
            (int Dx, int Dy)[] all = [.. _pieces.Keys.Concat(_pieces.Keys.Select(p => IsUpright ? (-p.Dx, p.Dy) : (p.Dx, -p.Dy))).Distinct()];
            _sweep = all;
            return all;
        }
        // A little less than its corners reach, or it would want squares that it hardly touches.
        var reach = Math.Sqrt(_pieces.Keys.Max(p => p.Dx * p.Dx + p.Dy * p.Dy)) + 0.4;
        var (limit, far) = (reach * reach, WheelReach + 1);
        var swept = new List<(int Dx, int Dy)>();
        for (var dx = -far; dx <= far; dx++)
            for (var dy = -far; dy <= far; dy++)
                if (Nearest(dx) + Nearest(dy) < limit) swept.Add((dx, dy));
        (int Dx, int Dy)[] reachable = [.. swept];
        _sweep = reachable;
        return reachable;

        static double Nearest(int off) => Math.Pow(Math.Max(0, Math.Abs(off) - 0.5), 2);
    }

    internal static (int Dx, int Dy) Turned((int Dx, int Dy) piece, int turn) => turn switch { > 0 => (-piece.Dy, piece.Dx), < 0 => (piece.Dy, -piece.Dx), _ => piece };

    internal void Add((int Dx, int Dy) off, Tile tile)
    {
        _pieces.Add(off, tile);
        _sweep = null;
        _reach = null;
    }

    /// <summary>Takes one block off, and whatever only hung on by it.</summary>
    internal IReadOnlyList<((int Dx, int Dy) Off, Tile Tile)> Take((int Dx, int Dy) off)
    {
        var gone = new List<((int, int), Tile)>();
        if (!_pieces.Remove(off, out var tile)) return gone;
        _sweep = null;
        _reach = null;
        gone.Add((off, tile));
        var held = Held();
        foreach (var (piece, loose) in _pieces.Where(p => !held.Contains(p.Key)).ToArray())
        {
            _pieces.Remove(piece);
            gone.Add((piece, loose));
        }
        return gone;
    }

    /// <summary>Whatever block may hang straight from a machine of a kind.</summary>
    private static bool IsRoot(MachineKind kind, bool isUpright, (int Dx, int Dy) off) =>
        IsHinged(kind) ? isUpright ? off is (0, 1 or -1) : off is (1 or -1, 0) : off is (0, 0);

    /// <summary>
    /// Everything joined to where it hangs, one block to the next. Each column of a cart goes up and down by itself, so
    /// there only the beds are joined to each other, and whatever else there is stands on its own bed.
    /// </summary>
    private HashSet<(int Dx, int Dy)> Held()
    {
        var held = new HashSet<(int Dx, int Dy)>(_pieces.Keys.Where(p => IsRoot(Kind, IsUpright, p)));
        var queue = new Queue<(int Dx, int Dy)>(held);
        while (queue.TryDequeue(out var at))
            foreach (var step in Steps)
            {
                var next = (at.Dx + step.Dx, at.Dy + step.Dy);
                if (_pieces.ContainsKey(next) && (Kind != MachineKind.Cart || at.Dy == 0 || next.Item1 == at.Dx) && held.Add(next)) queue.Enqueue(next);
            }
        return held;
    }

    /// <summary>Anything that is built with can ride but a claim stone, whose place is what it is for, and half of a double chest.</summary>
    public static bool CanCarry(Tile tile) => tile.IsPlaceable() && tile is not (Tile.ClaimStone or Tile.ChestWest or Tile.ChestEast);

    /// <summary>Makes one from what a save or a host says. Null if nothing could be built that way.</summary>
    internal static Machine? From(int number, MachineKind kind, DimensionId dimension, bool isUpright, Motion motion, IReadOnlyCollection<((int Dx, int Dy) Off, Tile Tile)> pieces)
    {
        if (!Enum.IsDefined(kind) || !motion.IsSound || pieces.Count is 0 or > Most || (isUpright && !IsHinged(kind))) return null;
        if (pieces.Any(p => !CanCarry(p.Tile) || !CanReach(kind, p.Off)) || pieces.DistinctBy(p => p.Off).Count() != pieces.Count) return null;
        var machine = new Machine(number, kind, dimension, isUpright, motion, pieces);
        if (machine.RunsOnTrack && machine._pieces.GetValueOrDefault((0, 0)) != machine.Bed) return null;
        // The rotator is in the way of anything that would fill its own square.
        if (IsHinged(kind) && machine._pieces.ContainsKey((0, 0))) return null;
        if (machine.Spins && motion.IsSettled && motion.IsTurned) return null;
        return machine.Held().Count == pieces.Count ? machine : null;
    }
}
