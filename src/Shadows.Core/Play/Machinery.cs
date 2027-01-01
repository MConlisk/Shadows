using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>Someone who may be standing on a machine, or in its way.</summary>
internal readonly record struct Passenger(Body Body, DimensionId Dimension, Func<int, int, Tile> TileAt);

/// <summary>
/// Runs every machine. A host and its guests run them alike, a tick at a time and right after everyone has moved, so a
/// guest riding one can work out where that takes them before the host has said so. Only a host sets them off.
///
/// Two rules hold wherever a machine goes: it never comes to be in a square that is filled, and it never moves anyone to
/// where they don't fit. Whatever would break either of them stops it instead.
/// </summary>
/// <param name="engines">What an elevator and a cart run on. A guest has none, and never sets anything off.</param>
internal sealed class Machinery(Lands lands, ClaimBook claims, Engines? engines = null)
{
    /// <summary>In squares a second, and how much faster it gets in each.</summary>
    private const double PlatformTop = 8, CartTop = 13, Gathering = 14, Slowest = 0.6;
    private const double QuarterTurn = 1.1, GateTurn = 0.5;
    /// <summary>Seconds to go all the way round.</summary>
    private const double WheelTurn = 5, VaneTurn = 3;
    /// <summary>How far to either side and up or down a detector notices anyone.</summary>
    public const int Notices = 5;

    private readonly HashSet<DimensionId> _noticing = [];
    private readonly List<Machine> _moving = [];
    private readonly List<Passenger> _near = [];

    /// <summary>Every block near a place that is on the move and would stop someone, on the same lap of the world as that place.</summary>
    public static IReadOnlyList<Box> BoxesNear(Lands lands, DimensionId id, double x)
    {
        List<Box>? all = null;
        foreach (var machine in lands.Machines.In(id))
            if (machine is { IsSettled: false, RunsOnTrack: true })
                foreach (var box in BoxesOf(machine, lands.LayoutOf(id), x)) if (Math.Abs(box.Left - x) < 24) (all ??= []).Add(box);
        return all ?? (IReadOnlyList<Box>)[];
    }

    /// <summary>The number of whatever is taking someone along, or 0.</summary>
    public static int UnderfootOf(Lands lands, DimensionId id, Body body)
    {
        foreach (var machine in lands.Machines.In(id))
            if (machine is { IsSettled: false, RunsOnTrack: true } && BoxesOf(machine, lands.LayoutOf(id), body.X).Any(b => body.IsOn(b))) return machine.Number;
        return 0;
    }

    /// <summary>Whether something moving is in a square, or is about to need it. Nothing else may be put there.</summary>
    public static bool IsInUse(Lands lands, DimensionId id, Spot spot)
    {
        foreach (var machine in lands.Machines.In(id))
        {
            var (layout, motion) = (lands.LayoutOf(id), machine.Motion);
            if (machine.IsSettled && !motion.IsTurned) continue;
            if (IsAt(motion.At, 0)) return true;
            // One that turns has to be able to turn back, one that spins to go round, and one that runs to get to the next square.
            if (machine.Spins ? machine.Sweep().Any(p => Is(new Spot(motion.At.X + p.Dx, motion.At.Row + p.Dy))) : machine.RunsOnTrack ? layout.TrackThrough(motion.At) is { } track && track.PlaceOf(motion.At) + motion.Way is >= 0 and var next && next < track.Length && IsAt(track[next], 0)
                : IsAt(motion.At, motion.Way)) return true;

            bool IsAt(Spot at, int turn) => machine.Pieces.Keys.Any(p => Is(machine.SquareOf(p, layout, at, turn)));
        }
        return false;

        bool Is(Spot at) => at.Row == spot.Row && Land.Around(at.X - spot.X) == 0;
    }

    /// <summary>Whether what is on the wall here is holding up something that is moving, so that it can't be changed.</summary>
    public static bool IsBusy(Lands lands, DimensionId id, Spot spot)
    {
        var layout = lands.LayoutOf(id);
        foreach (var machine in lands.Machines.In(id))
            if (!machine.IsSettled && (Track.Folded(spot) == machine.Motion.At || (machine.RunsOnTrack && layout.TrackThrough(spot) is { } track && track == layout.TrackThrough(machine.Motion.At)))) return true;
        return false;
    }

    /// <summary>Whether anything is on the move anywhere. Nearly always nothing is.</summary>
    public bool IsRunning => lands.Machines.All.Any(m => !m.IsSettled);

    /// <summary>One tick of everything that is on the move.</summary>
    /// <param name="isGuess">
    /// This is a guest working out what the host will find. They don't know of everyone who may be in the way, so what the
    /// host last said was held up stays where it is, and nothing that turns is shut until the host says so.
    /// </param>
    public void Step(IReadOnlyCollection<Passenger> passengers, double dt, bool isGuess = false)
    {
        _moving.Clear();
        foreach (var machine in lands.Machines.All) if (!machine.IsSettled) _moving.Add(machine);
        _moving.Sort((a, b) => a.Number.CompareTo(b.Number));
        foreach (var machine in _moving)
        {
            _near.Clear();
            foreach (var passenger in passengers) if (passenger.Dimension == machine.Dimension) _near.Add(passenger);
            if (machine.Spins) Spin(machine, _near, dt, isGuess);
            else if (!machine.RunsOnTrack) Turn(machine, _near, dt, isGuess);
            else if (!isGuess || machine.Motion.Speed > 0) Run(machine, _near, dt);
        }
    }

    /// <summary>Has every detector look round, and everything that turns do as its wire says.</summary>
    public void Signal(IEnumerable<Journey> people, IEnumerable<Beast> beasts)
    {
        Journey[] afoot = [.. people.Where(p => p.Fallen <= 0)];
        foreach (var id in afoot.Select(p => p.Here).Concat(_noticing).Distinct().ToArray())
        {
            var (layout, any, isNews) = (lands.LayoutOf(id), false, false);
            foreach (var at in layout.Detectors)
            {
                var fitting = lands.At(id, at.X).FittingAt(at.Row);
                var notices = Sees(fitting.Part, id, at, afoot, beasts);
                any |= notices;
                if (notices == fitting.IsOn) continue;
                lands.Fit(id, at.X, at.Row, fitting.Switch(notices));
                isNews = true;
                if (notices && layout.CircuitAt(at) is { } circuit) Call(id, circuit, sendsOn: false);
            }
            if (isNews) engines?.Tend(id);
            if (any) _noticing.Add(id);
            else _noticing.Remove(id);
        }
        foreach (var machine in lands.Machines.All)
        {
            if (machine.RunsOnTrack) continue;
            var on = lands.LayoutOf(machine.Dimension).IsOn(machine.Motion.At);
            if (on != machine.Motion.IsTurned) Swing(machine, on);
        }
    }

    /// <summary>
    /// Someone has pressed a button. Whatever runs on a track that its wire crosses comes to where they cross, or if it is
    /// there already goes on to the next place any wire does. Everything else looks to its own wire.
    /// Returns what there is to tell whoever pressed it, if they might wonder why nothing has happened.
    /// </summary>
    public Notice? Press(DimensionId id, Spot button)
    {
        var fitting = lands.At(id, button.X).FittingAt(button.Row);
        lands.Fit(id, button.X, button.Row, fitting.Switch(!fitting.IsOn));
        var layout = lands.LayoutOf(id);
        if (layout.CircuitAt(button) is not { } circuit) return new(NoticeKind.Unwired, A: 0);
        var why = Call(id, circuit, sendsOn: true);
        engines?.Tend(id);
        if (why is not null) return why;
        if (!circuit.Parts.Any(s => lands.At(id, s.X).FittingAt(s.Row).Part is var part && (part.IsTrack() || part.IsRotator())) && !circuit.Squares.Any(s => lands.At(id, s.X)[s.Row] == Tile.Lamp)) return new(NoticeKind.Unwired, A: 1);
        if (!layout.IsOn(button)) return null;
        if (engines?.WhyDark(id, circuit) is { } dark) return dark;
        foreach (var machine in lands.Machines.In(id))
            if (!machine.RunsOnTrack && machine is { IsSettled: true, Motion.IsTurned: false } && layout.CircuitAt(machine.Motion.At) == circuit && WayFor(machine) == 0) return new(NoticeKind.NoRoom, A: (int)machine.Kind);
        return null;
    }

    private bool Sees(Part detector, DimensionId id, Spot at, Journey[] people, IEnumerable<Beast> beasts)
    {
        return detector == Part.BeastDetector ? beasts.Any(b => !b.IsGentle && b.Dimension == id && IsNear(b.Body))
            : people.Any(p => p.Here == id && IsNear(p.Body) && (detector == Part.Detector || claims.MayBuild(p.Name, id, at.X) == (detector == Part.FriendDetector)));

        bool IsNear(Body body) => Math.Abs(Land.Between(at.X + 0.5, body.X)) <= Notices && Math.Abs(at.Row + 0.5 - body.Waist) <= Notices;
    }

    /// <summary>Returns why something that was called isn't coming, if there is anything it lacks.</summary>
    private Notice? Call(DimensionId id, Circuit circuit, bool sendsOn)
    {
        var (layout, why) = (lands.LayoutOf(id), (Notice?)null);
        foreach (var machine in lands.Machines.In(id))
        {
            if (!machine.RunsOnTrack || layout.TrackThrough(machine.Motion.At) is not { } track) continue;
            var (first, last) = EndsFor(machine, track);
            int[] calls = Stops(at => layout.CircuitAt(at) == circuit);
            if (calls.Length == 0 || last < first) continue;
            var (motion, here) = (machine.Motion, track.PlaceOf(machine.Motion.At));
            if (motion.Goal is { } going && calls.Contains(track.PlaceOf(going))) continue;
            var to = calls.MinBy(c => Math.Abs(c - here));
            if (to == here && motion.IsSettled)
            {
                if (!sendsOn) continue;
                var all = Stops(at => layout.CircuitAt(at) is not null);
                // With nowhere else to stop, it goes to whichever end is further off.
                if (all.Length < 2) all = [here, here - first > last - here ? first : last];
                var ahead = all.Where(s => Math.Sign(s - here) == motion.Way).ToArray();
                var behind = all.Where(s => Math.Sign(s - here) == -motion.Way).ToArray();
                if (ahead.Length + behind.Length == 0) continue;
                to = (ahead.Length > 0 ? ahead : behind).MinBy(s => Math.Abs(s - here));
            }
            if (Lacks(machine, track, Math.Abs(to - here) - (motion.Goal is { } was ? Math.Abs(track.PlaceOf(was) - here) : 0)) is { } lacks) why ??= lacks;
            else Send(machine, track, to);

            // A cart too wide to stop right where a wire is stops as near as it can.
            int[] Stops(Func<Spot, bool> isOne) => [.. Enumerable.Range(0, track.Length).Where(n => isOne(track[n])).Select(n => Math.Clamp(n, first, Math.Max(first, last))).Distinct()];
        }
        return why;
    }

    /// <summary>What keeps something from setting off, if anything does. A cart pays for its way before it goes, so that it never stops half way for want of coal.</summary>
    /// <param name="further">Squares more than it is on its way to go already.</param>
    private Notice? Lacks(Machine machine, Track track, int further) => machine.Kind == MachineKind.Cart ? engines?.Stoke(machine, further) : engines?.WhyNoLift(machine, track);

    /// <summary>How far along a track something can go either way. Every column of a cart has to have track under it.</summary>
    private static (int First, int Last) EndsFor(Machine machine, Track track) =>
        machine.Kind == MachineKind.Cart ? (-machine.Reach.West, track.Length - 1 - machine.Reach.East) : (0, track.Length - 1);

    private void Send(Machine machine, Track track, int to)
    {
        var motion = machine.Motion;
        var here = track.PlaceOf(motion.At);
        var way = to > here ? 1 : to < here ? -1 : -motion.Way;
        if (motion.Progress > 0 && way != motion.Way)
            // Between two squares and wanted back the way it came, it is on its way from the one ahead.
            motion = motion with { At = Track.Folded(track[here + motion.Way]), Progress = 1 - motion.Progress, Speed = 0 };
        lands.Move(machine, motion with { Way = way, Goal = Track.Folded(track[to]), IsSettled = false });
    }

    private void Run(Machine machine, IReadOnlyList<Passenger> near, double dt)
    {
        var (layout, motion) = (lands.LayoutOf(machine.Dimension), machine.Motion);
        if (layout.TrackThrough(motion.At) is not { } track || motion.Goal is not { } goal || track.PlaceOf(goal) is < 0)
        {
            lands.Move(machine, motion.Stopped);
            return;
        }
        var (here, to) = (track.PlaceOf(motion.At), track.PlaceOf(goal));
        var left = (to - here) * motion.Way - motion.Progress;
        if (left <= 1e-9 || (motion.Progress == 0 && !IsClear(machine, layout, track[here + motion.Way])))
        {
            lands.Move(machine, motion.Stopped);
            return;
        }
        // Gathers speed, and loses it in time to stop where it should.
        var speed = Math.Max(Slowest, Math.Min(Math.Min(machine.Kind == MachineKind.Cart ? CartTop : PlatformTop, motion.Speed + Gathering * dt), Math.Sqrt(2 * Gathering * left)));
        var next = motion with { Speed = speed, Progress = motion.Progress + Math.Min(left, speed * dt) };
        if (next.Progress >= 1 - 1e-9)
        {
            here += motion.Way;
            next = next with { At = Track.Folded(track[here]), Progress = Math.Max(0, next.Progress - 1) };
            if (next.Progress < 1e-9 || here == to || !IsClear(machine, layout, track[here + motion.Way])) next = here == to ? next.Stopped : next with { Progress = 0 };
        }
        // Whoever is in the way holds it up until they move, or it does something else.
        if (!TryCarry(machine, layout, next, near)) next = motion with { Speed = 0 };
        lands.Move(machine, next);
    }

    /// <summary>
    /// Whether every block of something could be at a square of its track. It may go over wild land, and over whatever
    /// land that square of track is on, since only someone who may build there can have laid it. Anywhere else it may not.
    /// </summary>
    private bool IsClear(Machine machine, Layout layout, Spot at)
    {
        var land = claims.At(machine.Dimension, at.X);
        foreach (var piece in machine.Pieces.Keys)
            if (!IsFree(machine, machine.SquareOf(piece, layout, at, 0), land)) return false;
        return true;
    }

    private bool IsFree(Machine machine, Spot square, Stronghold? land) =>
        square.Row is > 0 and < Column.Height && (claims.At(machine.Dimension, square.X) is not { } theirs || theirs == land)
        && lands.At(machine.Dimension, square.X)[square.Row].IsOpen() && !IsCrossed(machine, square);

    /// <summary>Whether some other machine on the move has any of a square, whatever that part of it is.</summary>
    private bool IsCrossed(Machine machine, Spot square) =>
        lands.Machines.In(machine.Dimension).Any(o => o != machine && o is { IsSettled: false, RunsOnTrack: true } && BoxesOf(o, lands.LayoutOf(o.Dimension), square.X, isWhole: true).Any(b => IsIn(b, square)));

    private static bool IsIn(Box box, Spot square) => Math.Abs(box.Left - square.X) < 1 - 1e-9 && Math.Abs(box.Top - square.Row) < 1 - 1e-9;

    /// <summary>
    /// Takes everyone along who stands on something, and out of the way anyone it would run into, all of them or none.
    /// False if somebody wouldn't fit where that would put them.
    /// </summary>
    private bool TryCarry(Machine machine, Layout layout, Motion next, IReadOnlyList<Passenger> near)
    {
        var moves = new List<(Body Body, double X, double Feet)>();
        foreach (var (body, _, tileAt) in near)
        {
            Box[] from = [.. BoxesOf(machine, layout, body.X)];
            if (from.Length == 0 || from.Min(b => Math.Abs(b.Left - body.X)) > 6) continue;
            Box[] to = [.. BoxesOf(machine, layout, body.X, next)];
            // Where it goes, with this machine wherever it will then be, and any other where it is.
            Box[] others = [.. lands.Machines.In(machine.Dimension).Where(o => o != machine && o is { IsSettled: false, RunsOnTrack: true }).SelectMany(o => BoxesOf(o, layout, body.X))];
            var on = Array.FindIndex(from, b => body.IsOn(b));
            if (on >= 0)
            {
                var (dx, dy) = (to[on].Left - from[on].Left, to[on].Top - from[on].Top);
                var (x, middle) = (body.X + dx, to.Average(b => b.Left) + 0.5);
                if (Place(x) is { } there) moves.Add((body, x, there));
                // Held back by a wall beside it while the floor goes on without them, unless that would leave them in the way.
                else if (dy <= 1e-9 && dx != 0 && Place(body.X) is { } still) moves.Add((body, body.X, still));
                // Standing over the edge, they are nudged in off it.
                else if (Enumerable.Range(1, 8).Select(n => x + Math.Sign(middle - x) * n * 0.2).Where(c => Place(c) is not null).Cast<double?>().FirstOrDefault() is { } inside) moves.Add((body, inside, Place(inside)!.Value));
                else if (dy < 0 || to.Any(b => body.Overlaps(b))) return false;

                double? Place(double x)
                {
                    var tops = to.Where(b => body.IsAbreast(b, x) && Math.Abs(b.Top - body.Feet) < 1.05).ToArray();
                    var feet = tops.Length > 0 ? tops.Min(b => b.Top) : body.Feet + dy;
                    return body.Fits(tileAt, [.. others, .. to], x, feet) ? feet : null;
                }
            }
            else if (Array.FindIndex(to, b => body.Overlaps(b)) is >= 0 and var hit)
            {
                var (x, feet) = (body.X + to[hit].Left - from[hit].Left, body.Feet + to[hit].Top - from[hit].Top);
                if (!body.Fits(tileAt, [.. others, .. to], x, feet)) return false;
                moves.Add((body, x, feet));
            }
        }
        foreach (var (body, x, feet) in moves) body.Carry(x, feet);
        return true;
    }

    /// <summary>
    /// Every block of something on a track where it is this moment, on the lap of the world nearest to a place. Only the
    /// ones that would stop someone, unless all are asked for. Nobody is stopped by a door while it is on its way
    /// somewhere, or whoever stood in one could never set off.
    /// </summary>
    private static IEnumerable<Box> BoxesOf(Machine machine, Layout layout, double x, Motion? motion = null, bool isWhole = false)
    {
        foreach (var (off, tile) in machine.Pieces)
            if ((isWhole || (tile.IsSolid() && tile != Tile.Door)) && machine.PlaceOf(off, layout, motion ?? machine.Motion) is var (left, top)) yield return new Box(x + Land.Between(x, left), top);
    }

    /// <summary>Sets something turning that hangs from a rotator, or has it come back to how it was built.</summary>
    private void Swing(Machine machine, bool on)
    {
        var motion = machine.Motion;
        // Something that is on its way back already can always go on from there.
        if (on && motion.Progress == 0)
        {
            var way = WayFor(machine);
            if (way == 0) return;
            motion = motion with { Way = way };
        }
        lands.Move(machine, motion with { IsTurned = on, IsSettled = false });
    }

    /// <summary>
    /// Which way there is room for something to turn, or 0 if there is none. A bridge goes up sooner than down, a gate takes
    /// up no room that it hasn't already, and what spins needs all it will come through to be clear.
    /// </summary>
    private int WayFor(Machine machine)
    {
        if (machine.Kind == MachineKind.Gate) return 1;
        var (layout, at) = (lands.LayoutOf(machine.Dimension), machine.Motion.At);
        var land = claims.At(machine.Dimension, at.X);
        var own = machine.IsShown ? machine.Pieces.Keys.Select(p => machine.SquareOf(p, layout, at, 0)).ToHashSet() : [];
        if (machine.Spins) return machine.Sweep().All(p => IsMine(new Spot(at.X + p.Dx, at.Row + p.Dy))) ? 1 : 0;
        int[] ways = machine.Pieces.Keys.Sum(p => p.Dx) > 0 ? [-1, 1] : [1, -1];
        return Array.Find(ways, w => machine.Pieces.Keys.All(p => IsMine(machine.SquareOf(p, layout, at, w))));

        bool IsMine(Spot square) => own.Contains(square) || IsFree(machine, square, land);
    }

    /// <summary>What is turning is in nobody's way until it is round, and doesn't come to rest on anyone.</summary>
    private void Turn(Machine machine, IReadOnlyList<Passenger> near, double dt, bool isGuess)
    {
        var motion = machine.Motion;
        var by = dt / (machine.Kind == MachineKind.Bridge ? QuarterTurn : GateTurn);
        var next = motion with { Progress = Math.Clamp(motion.Progress + (motion.IsTurned ? by : -by), 0, 1) };
        var isRound = next.Progress == (motion.IsTurned ? 1 : 0);
        var isEdgeOn = machine.Kind == MachineKind.Gate && motion.IsTurned;
        if (isRound && !isGuess && (isEdgeOn || CanRest(machine, near))) next = next with { IsSettled = true };
        lands.Move(machine, next);
    }

    /// <summary>Round and round while it is switched on. Switched off, it goes on to where it was built, and stops there once there is room.</summary>
    private void Spin(Machine machine, IReadOnlyList<Passenger> near, double dt, bool isGuess)
    {
        var motion = machine.Motion;
        var progress = motion.Progress + dt / (machine.Kind == MachineKind.Wheel ? WheelTurn : VaneTurn);
        var next = motion with { Progress = motion.IsTurned ? progress % 1 : Math.Min(1, progress) };
        lands.Move(machine, progress >= 1 && !motion.IsTurned && !isGuess && CanRest(machine, near) ? new Motion(motion.At) : next);
    }

    /// <summary>Whether something that turns can come to rest where its motion says. Something may have run in under it since it was last there.</summary>
    private bool CanRest(Machine machine, IReadOnlyList<Passenger> near)
    {
        var layout = lands.LayoutOf(machine.Dimension);
        foreach (var (piece, tile) in machine.Pieces)
        {
            var at = machine.SquareOf(piece, layout);
            if (lands.At(machine.Dimension, at.X).IsCarried(at.Row) || IsCrossed(machine, at)) return false;
            if (tile.IsSolid() && near.Any(p => p.Body.Overlaps(new Box(p.Body.X + Land.Between(p.Body.X, at.X), at.Row)))) return false;
        }
        return true;
    }
}
