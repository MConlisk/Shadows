using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>Something on a stronghold's land that wants mending, and what it takes.</summary>
/// <param name="At">Its first square, which nothing else has. It is how a player says which they mean.</param>
/// <param name="Step">How far gone it is: 1 still stands, 2 is a cave with some of the timbers left, 3 is a smaller one, and 4 is a mound.</param>
/// <param name="Squares">How many squares of it there are to put right.</param>
public sealed record Mend(Spot At, int Step, int Squares, Item Card = default)
{
    /// <summary>Squares that one piece of wood and one of stone put right by a step.</summary>
    public const int SquaresEach = 20;

    /// <summary>It is an insured building, put back as it was for the card rather than for wood and stone.</summary>
    public bool IsInsured => !Card.IsNothing;

    /// <summary>Whatever it was built of, it is mended with the plainest things there are. Insurance is already paid for.</summary>
    public IReadOnlyList<(Item Item, int Count)> Needs => IsInsured ? [] : [(Tile.Wood, Count), (Tile.Stone, Count)];

    private int Count => (Squares * Step + SquaresEach - 1) / SquaresEach;

    /// <summary>All there is to mend on some land, the furthest gone first. A guest works out the same as their host does.</summary>
    public static IReadOnlyList<Mend> On(Stronghold land, Lands lands) => [.. BuildingsOn(land, lands).Select(b => Of(b)).OrderByDescending(m => m.Step).ThenBy(m => (m.At.X, m.At.Row))];

    /// <summary>What there is to mend or rebuild on some land, with an insurance card in hand: insured buildings first, and the furthest gone of the rest next.</summary>
    public static IReadOnlyList<Mend> On(Stronghold land, Lands lands, PolicyBook policies, string holder, Pack pack)
    {
        var worn = BuildingsOn(land, lands).Select(Of).ToList();
        var insured = new List<Mend>();
        foreach (var (item, count) in pack.List)
        {
            if (item.AsPolicy is not null && count > 0 && policies[item] is { } policy && policy.Holder == holder && policy.Dimension == land.Dimension && land.Covers(policy.At.X))
            {
                if (IsAsBuilt(lands, policy)) continue;
                worn.RemoveAll(m => m.At == policy.At);
                insured.Add(new Mend(policy.At, 0, policy.Squares, item));
            }
        }
        return [.. insured.OrderBy(m => (m.At.X, m.At.Row)), .. worn.OrderByDescending(m => m.Step).ThenBy(m => (m.At.X, m.At.Row))];
    }

    /// <summary>Whether there is anything at all to mend.</summary>
    public static bool IsAnyOn(Stronghold land, Lands lands) => BuildingsOn(land, lands).Any();

    /// <summary>Whether there is anything at all to mend, or to put back from an insurance card.</summary>
    public static bool IsAnyOn(Stronghold land, Lands lands, PolicyBook policies, string holder, Pack pack) => On(land, lands, policies, holder, pack).Count > 0;

    internal static IEnumerable<Building> BuildingsOn(Stronghold land, Lands lands) => lands.BuildingsIn(land.Dimension).Where(b => b.Decay > 0 && land.Covers(b.Middle));

    internal static Mend Of(Building building) => new(building.Corner, building.Decay, building.IsFallen
        ? building.State!.Shape.Squares.Count(s => !s.Tile.IsOpen())
        : building.Placed.Count(p => !BuildingShape.Outlasts(p.Tile)));

    /// <summary>Whether everything that a policy covers is still standing just as it was.</summary>
    private static bool IsAsBuilt(Lands lands, Policy policy)
    {
        var shape = policy.Shape;
        var squares = shape.Squares.Select(s => s.At).ToHashSet();
        if (lands.BuildingsIn(policy.Dimension).Any(b => b.Decay > 0 && (b.Corner == policy.At || b.Placed.Any(p => squares.Contains(p.At))))) return false;
        foreach (var (at, tile) in shape.Squares)
            if (lands.At(policy.Dimension, at.X)[at.Row] != tile) return false;
        foreach (var (at, fitting) in shape.Fittings)
            if (lands.At(policy.Dimension, at.X).FittingAt(at.Row) != fitting) return false;
        var live = lands.Machines.In(policy.Dimension).ToList();
        foreach (var wanted in shape.Machines)
        {
            var n = live.FindIndex(m => SameMachine(m, wanted));
            if (n < 0) return false;
            live.RemoveAt(n);
        }
        return true;
    }

    internal static bool SameMachine(Machine one, Machine other) => SameParts(one, other) && one.Motion.At == other.Motion.At && one.Motion.Way == other.Motion.Way;

    internal static bool SameParts(Machine one, Machine other) =>
        one.Kind == other.Kind && one.IsUpright == other.IsUpright && one.Pieces.Count == other.Pieces.Count
        && one.Pieces.All(piece => other.Pieces.TryGetValue(piece.Key, out var tile) && tile == piece.Value);
}

/// <summary>
/// What becomes of whatever people have built, when a round of the darkness is over. Every building has one state: its
/// shape, its decay, and how long nobody has visited it. In its own dimension it shows at its decay; in another it shows
/// at its decay plus the distance. A cycle makes decay grow for every building nobody came to, and after the fifth step
/// there is nothing.
///
/// None of it is lost until then. Its shape is kept, and whoever holds the land can have it back exactly as it was. So
/// only what nobody comes back to is ever gone for good.
///
/// Claim stones and chests outlast everything, with all that is in them. So do mines, the town, and any small thing that
/// was never a building.
/// </summary>
/// <param name="leave">Leaves something lying in the world.</param>
internal sealed class Decay(Lands lands, EditBook edits, ClaimBook claims, ChestBook chests, Action<string, DimensionId, double, double, IReadOnlyList<(Item Item, int Count)>> leave)
{
    /// <summary>Whose the things are that were in something that nobody had claimed.</summary>
    private const string Nobody = "somebody";

    /// <summary>Someone has come to a building. It is fresh again, and may be restored.</summary>
    public void Visit(DimensionId id, double x, double feet)
    {
        var at = new Spot((int)Math.Floor(x), (int)Math.Floor(feet));
        foreach (var building in lands.BuildingsIn(id))
        {
            if (!CanDecay(id, building) || !building.Holds(at)) continue;
            if (building.State is { } state)
            {
                state.Visited = true;
                state.Stale = 0;
            }
            else edits.MarkVisited(id, building.Placed.Select(p => p.At));
        }
    }

    /// <summary>Whether this is a building that wears down, and not a site or anything in the town.</summary>
    internal bool CanDecay(DimensionId id, Building building) =>
        !lands.Town.Covers(id, building.Middle) && (lands.Sites.At(id, building.Middle) is not { } site || (site.IsUnder && !site.IsAtDepth(building.Corner.Row)));

    /// <summary>A round is over. Every building nobody came to grows staler and a step further gone.</summary>
    public void Wear()
    {
        foreach (var id in edits.Touched.ToArray())
        {
            var all = lands.BuildingsIn(id);
            var changed = false;
            foreach (var building in all.ToArray())
            {
                if (!CanDecay(id, building)) continue;
                if (building.State is { } state)
                {
                    if (state.Visited)
                    {
                        state.Visited = false;
                        continue;
                    }
                    state.Stale++;
                    changed = true;
                    if (state.Decay == BuildingState.First)
                    {
                        Fell(id, building, all, state);
                    }
                    else if (state.Decay < BuildingState.Last)
                    {
                        state.Decay++;
                        // A hill that is lower than it was has no holes over it. Whatever was dug into the land itself is still dug.
                        foreach (var at in OpenAir(id, building, all).ToArray()) edits.Clear(id, at);
                    }
                    else
                    {
                        edits.RemoveState(id, state);
                        foreach (var at in OpenAir(id, building, all).ToArray()) edits.Clear(id, at);
                    }
                }
                else if (!building.Placed.Any(p => edits.IsVisited(id, p.At)))
                {
                    if (Capture(id, building, all) is { } shape)
                    {
                        edits.AddState(id, new BuildingState(shape, BuildingState.First, stale: 1));
                        changed = true;
                    }
                }
            }
            if (changed) lands.Overhaul(id);
        }
        edits.ClearVisits();
    }

    /// <summary>Squares above the ground right by something that somebody has cleared, and that are no part of anything else that stands there.</summary>
    private IEnumerable<Spot> OpenAir(DimensionId id, Building building, IReadOnlyList<Building> all)
    {
        var others = all.Where(b => b != building && !b.IsFallen).SelectMany(b => b.Rooms).ToHashSet();
        return from e in edits.In(id) where e.Tile == Tile.Air && e.Row < lands.GroundAt(id, e.X) let at = new Spot(e.X, e.Row) where building.Holds(at) && !others.Contains(at) select at;
    }

    private (Spot At, Tile Tile)[] SquaresOf(DimensionId id, Building building, IReadOnlyList<Building> all) =>
        [.. building.Placed.Concat(building.Rooms.Union(OpenAir(id, building, all)).Select(at => (At: at, Tile: edits.At(id, at.X, at.Row) ?? Tile.Air)))
            .Where(s => edits.At(id, s.At.X, s.At.Row) == s.Tile && !BuildingShape.Outlasts(s.Tile))];

    /// <summary>What it was built as, ready to keep as its state or as a plan for insurance.</summary>
    private BuildingShape? Capture(DimensionId id, Building building, IReadOnlyList<Building> all)
    {
        var squares = SquaresOf(id, building, all);
        if (!Array.Exists(squares, s => Building.IsPiece(s.Tile))) return null;
        var (_, walls) = WallsOf(id, building);
        Machine[] machines = [.. lands.Machines.In(id).Where(m => walls.ContainsKey(m.Motion.At)).Select(Snapshot)];
        return new BuildingShape(squares, [.. walls.Select(w => (w.Key, w.Value))], machines);
    }

    /// <summary>A copy of something that moves, at rest, for a plan that outlasts it.</summary>
    private static Machine Snapshot(Machine machine)
    {
        var motion = machine.RunsOnTrack ? machine.Motion.Stopped : new Motion(machine.Motion.At) { Way = machine.Motion.Way };
        return Machine.From(0, machine.Kind, machine.Dimension, machine.IsUpright, motion, [.. machine.Pieces.Select(p => (p.Key, p.Value))])!;
    }

    /// <summary>What a building is now, if it is the sort of thing that can be insured.</summary>
    internal BuildingShape? Blueprint(DimensionId id, Building building) =>
        CanDecay(id, building) && !building.IsFallen ? Capture(id, building, lands.BuildingsIn(id)) : null;

    /// <summary>
    /// Puts an insured building back just as its plan has it. Whatever has been built over it comes away, all but claim
    /// stones and chests, and so does anything of its own there is no longer room for.
    /// </summary>
    internal IReadOnlyList<(Item Item, int Count)>? Rebuild(DimensionId id, BuildingShape shape)
    {
        if (!shape.IsSound) return null;
        var squares = shape.Squares.Select(s => s.At).ToHashSet();
        foreach (var old in edits.StatesIn(id).ToArray())
            if (old.Shape.Squares.Any(s => squares.Contains(s.At))) edits.RemoveState(id, old);
        var state = new BuildingState(shape, BuildingState.Last);
        var building = Building.Of(state, id, lands.GroundAt);
        var over = new List<(Item Item, int Count)>();
        PutBack(id, building, state, over, other => !other.Placed.Any(p => squares.Contains(p.At)), keepsOwn: true);
        lands.Overhaul(id);
        return over;
    }

    private (Layout Layout, Dictionary<Spot, Fitting> Walls) WallsOf(DimensionId id, Building building)
    {
        var (layout, walls) = (lands.LayoutOf(id), new Dictionary<Spot, Fitting>());
        foreach (var (x, row, fitting) in edits.FittingsIn(id))
        {
            var at = new Spot(x, row);
            if (!building.Holds(at)) continue;
            walls[at] = fitting;
            // Half a track would be no use to what runs on it.
            if (layout.TrackThrough(at) is { } track) for (var n = 0; n < track.Length; n++) walls[Track.Folded(track[n])] = edits.FittingAt(id, track[n].X, track[n].Row);
        }
        return (layout, walls);
    }

    /// <summary>Something that stood no longer does. All there was to it is kept, but for what was in it, which is left lying.</summary>
    private void Fell(DimensionId id, Building building, IReadOnlyList<Building> all, BuildingState state)
    {
        var squares = SquaresOf(id, building, all);
        if (!Array.Exists(squares, s => Building.IsPiece(s.Tile))) return;
        var (layout, walls) = WallsOf(id, building);
        var spilled = new List<(Item Item, int Count)>();
        Machine[] machines = [.. lands.Machines.In(id).Where(m => walls.ContainsKey(m.Motion.At))];
        foreach (var machine in machines)
        {
            foreach (var (off, tile) in machine.Pieces) if (tile.IsChest() || off == Machine.First) spilled.AddRange(chests.BreakOff(machine.Number, off));
            lands.Remove(machine.Number);
            // What spins is never at rest switched on, and what turns comes back as it was built.
            machine.Motion = machine.RunsOnTrack ? machine.Motion.Stopped : new Motion(machine.Motion.At) { Way = machine.Motion.Way };
        }
        foreach (var (at, fitting) in walls)
        {
            if (fitting.Part is Part.Burner or Part.Grinder) spilled.AddRange(chests.Break(id, at));
            edits.Fit(id, at.X, at.Row, default);
        }
        foreach (var (at, _) in squares) edits.Clear(id, at);
        state.Shape = new BuildingShape(squares, [.. walls.Select(w => (w.Key, w.Value))], machines);
        state.Decay = 2;
        state.Geometry = null;

        if (spilled.Count == 0) return;
        (Item Item, int Count)[] heap = [.. spilled.GroupBy(s => s.Item).Select(g => (g.Key, g.Sum(s => s.Count)))];
        // At the foot of the stone, where whoever it belongs to is bound to come by.
        if (claims.At(id, building.Middle) is { IsCommon: false } land) leave(land.Claims[0].Holder, id, land.Claims[0].X + 0.5, land.Claims[0].Row + 1, heap);
        else leave(Nobody, id, building.Middle + 0.5, lands.GroundAt(id, building.Middle), heap);
    }

    /// <summary>
    /// Has something on some land be as it was built. Whatever has been put in its place since comes away, all but claim
    /// stones and chests. Returns that, and anything of its own that there is no longer room for. Null if there is no such thing there.
    /// </summary>
    public IReadOnlyList<(Item Item, int Count)>? PutRight(Stronghold land, Mend mend)
    {
        var id = land.Dimension;
        if (Mend.BuildingsOn(land, lands).FirstOrDefault(b => b.Corner == mend.At && b.Decay == mend.Step) is not { } building) return null;
        var over = new List<(Item, int)>();
        if (building.State is { } state)
        {
            if (building.IsFallen) PutBack(id, building, state, over);
            else edits.RemoveState(id, state);
        }
        lands.Overhaul(id);
        return over;
    }

    private void PutBack(DimensionId id, Building building, BuildingState state, List<(Item Item, int Count)> over, Func<Building, bool>? isOther = null, bool keepsOwn = false)
    {
        var others = lands.BuildingsIn(id).Where(b => b != building && b.Decay == 0 && (isOther?.Invoke(b) ?? true)).ToArray();
        edits.RemoveState(id, state);
        var layout = lands.LayoutOf(id);
        var shape = state.Shape;
        var was = shape.Fittings.ToDictionary(f => f.At, f => f.Fitting);
        var squares = shape.Squares.Select(s => s.At).ToHashSet();
        var walls = was.Keys.ToHashSet();
        foreach (var at in squares.Where(building.Holds)) walls.Add(at);
        var planned = shape.Machines.ToList();
        // Anything that moves and was put on what stood here since is taken apart first, with what was in it.
        foreach (var machine in lands.Machines.In(id).ToArray())
        {
            Track? track = machine.RunsOnTrack ? layout.TrackThrough(machine.Motion.At) : null;
            var anchor = Track.Folded(machine.Motion.At);
            if (!walls.Contains(anchor)
                && !(track is not null && Enumerable.Range(0, track.Length).Any(n => walls.Contains(Track.Folded(track[n]))))
                && !machine.Pieces.Keys.Any(p => squares.Contains(Track.Folded(machine.SquareOf(p, layout))))) continue;
            if (keepsOwn)
            {
                // One of its own machines that is still there stays where it is, and is not put back a second time.
                var own = planned.FindIndex(w => Mend.SameParts(machine, w));
                if (own >= 0)
                {
                    planned.RemoveAt(own);
                    continue;
                }
            }
            if (others.Any(b => b.Holds(anchor))) continue;
            foreach (var (off, tile) in machine.Pieces)
            {
                if (tile.IsChest() || off == Machine.First) over.AddRange(chests.BreakOff(machine.Number, off));
                over.Add((tile.Yield(), 1));
            }
            lands.Remove(machine.Number);
        }
        foreach (var (at, tile) in shape.Squares)
        {
            var stands = edits.At(id, at.X, at.Row) ?? Tile.Air;
            var isTaken = BuildingShape.Outlasts(stands);
            if ((isTaken ? tile : stands) is var left && !left.IsOpen() && (isTaken || left != tile)) over.Add((left.Yield(), 1));
            if (!isTaken) edits.Record(id, at.X, at.Row, tile);
        }
        // Everything it had on its walls comes back as it was. Whatever has been put up since is handed back.
        foreach (var at in walls)
        {
            var (before, now) = (was.GetValueOrDefault(at), edits.FittingAt(id, at.X, at.Row));
            if (now == before) continue;
            // What another building has put back is not something put here since.
            if (before.IsNothing && others.Any(b => b.Holds(at))) continue;
            if (now.HasWire) over.Add((Part.Wire, 1));
            if (now.HasWall) over.Add((Part.BackWall, 1));
            if (now.Part != Part.None)
            {
                if (now.Part is Part.Burner or Part.Grinder) over.AddRange(chests.Break(id, at));
                over.Add((now.Part.Yield(), 1));
            }
            edits.Fit(id, at.X, at.Row, before);
        }
        lands.Rework(id);
        foreach (var machine in planned)
        {
            var restored = HasRoom(machine) ? Machine.From(lands.Machines.NextNumber, machine.Kind, id, machine.IsUpright, machine.Motion, machine.Pieces.Select(p => (p.Key, p.Value)).ToArray()) : null;
            if (restored is not null) lands.Put(restored);
            else over.AddRange(machine.Pieces.Values.Select(p => ((Item)p.Yield(), 1)));
        }
    }

    /// <summary>Whether something that ran on what has just been put back can run there again.</summary>
    private bool HasRoom(Machine machine)
    {
        var (id, at, layout) = (machine.Dimension, machine.Motion.At, lands.LayoutOf(machine.Dimension));
        return layout.PartAt(at.X, at.Row) == Machine.PartFor(machine.Kind) && lands.Machines.In(id).All(m => m.RunsOnTrack || m.Motion.At != at)
            && machine.Pieces.Keys.Select(p => machine.SquareOf(p, layout)).All(s => s.Row is > 0 and < Column.Height && (!machine.IsShown || lands.At(id, s.X)[s.Row].IsOpen()));
    }
}
