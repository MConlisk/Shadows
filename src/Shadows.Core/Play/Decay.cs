using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>Something on a stronghold's land that wants mending, and what it takes.</summary>
/// <param name="At">Its first square, which nothing else has. It is how a player says which they mean.</param>
/// <param name="Step">How far gone it is: 1 still stands, 2 is a cave with some of the timbers left, 3 is a smaller one, and 4 is a mound.</param>
/// <param name="Squares">How many squares of it there are to put right.</param>
public sealed record Mend(Spot At, int Step, int Squares)
{
    /// <summary>Squares that one piece of wood and one of stone put right by a step.</summary>
    public const int SquaresEach = 20;

    /// <summary>Whatever it was built of, it is mended with the plainest things there are.</summary>
    public IReadOnlyList<(Item Item, int Count)> Needs => [(Tile.Wood, Count), (Tile.Stone, Count)];

    private int Count => (Squares * Step + SquaresEach - 1) / SquaresEach;

    /// <summary>All there is to mend on some land, the furthest gone first. A guest works out the same as their host does.</summary>
    public static IReadOnlyList<Mend> On(Stronghold land, Lands lands) => [.. BuildingsOn(land, lands).Select(b => Of(b, land.Dimension, lands)).OrderByDescending(m => m.Step).ThenBy(m => (m.At.X, m.At.Row))];

    /// <summary>Whether there is anything at all to mend.</summary>
    public static bool IsAnyOn(Stronghold land, Lands lands) => BuildingsOn(land, lands).Any();

    internal static IEnumerable<Building> BuildingsOn(Stronghold land, Lands lands) => lands.BuildingsIn(land.Dimension).Where(b => b.Wear > 0 && land.Covers(b.Middle));

    internal static Mend Of(Building building, DimensionId id, Lands lands) =>
        new(building.Corner, building.Wear, building.Relic is { } relic ? relic.Squares.Count(s => !s.Tile.IsOpen()) : building.Placed.Count(p => lands.At(id, p.At.X).IsWorn(p.At.Row)));
}

/// <summary>
/// What becomes of whatever people have built, when a round of the darkness is over. Everything the corruption had overtaken
/// is a step further gone, and the steps are the same ones that take it apart from one click to the next: see
/// <see cref="Building"/>. After the first it still stands and does all it did. After the second it is a cave with some of the
/// timbers left, and after the fifth there is nothing.
///
/// None of it is lost until then. What it was like is kept, and whoever holds the land can have it back exactly as it was. So
/// only what nobody comes back to is ever gone for good.
///
/// Claim stones and chests outlast everything, with all that is in them. So do mines, and any small thing that was never a building.
/// </summary>
/// <param name="leave">Leaves something lying in the world.</param>
internal sealed class Decay(Lands lands, EditBook edits, ClaimBook claims, ChestBook chests, Action<string, DimensionId, double, double, IReadOnlyList<(Item Item, int Count)>> leave)
{
    /// <summary>Whose the things are that were in something that nobody had claimed.</summary>
    private const string Nobody = "somebody";

    /// <summary>A round is over, so everything the corruption had overtaken in it is a step further gone.</summary>
    public void Wear()
    {
        foreach (var id in edits.Touched.ToArray())
        {
            var all = lands.BuildingsIn(id);
            Building[] overtaken = [.. all.Where(b => lands.Blight.Overtook(id, b.Middle) && lands.Sites.At(id, b.Middle) is null && !lands.Town.Covers(id, b.Middle))];
            if (overtaken.Length == 0) continue;
            foreach (var building in overtaken) Wear(id, building, all);
            lands.Overhaul(id);
        }
    }

    /// <param name="all">Everything there is there, for what is another's to be left alone.</param>
    private void Wear(DimensionId id, Building building, IReadOnlyList<Building> all)
    {
        if (building.Relic is { } relic)
        {
            edits.Remove(id, relic);
            if (relic.Step < Relic.Last) edits.Add(id, relic.Worsen());
            // A hill that is lower than it was has no holes over it. Whatever was dug into the land itself is still dug.
            foreach (var at in OpenAir(id, building, all).ToArray()) edits.Clear(id, at);
        }
        else if (building.Wear == 0) foreach (var (at, _) in building.Placed.Where(p => !Relic.Outlasts(p.Tile)).ToArray()) edits.Wear(id, at);
        else Fell(id, building, all);
    }

    /// <summary>Squares above the ground right by something that somebody has cleared, and that are no part of anything else that stands there.</summary>
    private IEnumerable<Spot> OpenAir(DimensionId id, Building building, IReadOnlyList<Building> all)
    {
        var others = all.Where(b => b != building && b.Relic is null).SelectMany(b => b.Rooms).ToHashSet();
        return from e in edits.In(id) where e.Tile == Tile.Air && e.Row < lands.GroundAt(id, e.X) let at = new Spot(e.X, e.Row) where building.Holds(at) && !others.Contains(at) select at;
    }

    /// <summary>Something that stood no longer does. All there was to it is kept, but for what was in it, which is left lying.</summary>
    private void Fell(DimensionId id, Building building, IReadOnlyList<Building> all)
    {
        (Spot At, Tile Tile)[] squares = [.. building.Placed.Concat(building.Rooms.Union(OpenAir(id, building, all)).Select(at => (At: at, Tile: edits.At(id, at.X, at.Row) ?? Tile.Air)))
            .Where(s => edits.At(id, s.At.X, s.At.Row) == s.Tile && !Relic.Outlasts(s.Tile))];
        if (!Array.Exists(squares, s => Building.IsPiece(s.Tile))) return;

        var (layout, walls, spilled) = (lands.LayoutOf(id), new Dictionary<Spot, Fitting>(), new List<(Item Item, int Count)>());
        foreach (var (x, row, fitting) in edits.FittingsIn(id))
        {
            var at = new Spot(x, row);
            if (!building.Holds(at)) continue;
            walls[at] = fitting;
            // Half a track would be no use to what runs on it.
            if (layout.TrackThrough(at) is { } track) for (var n = 0; n < track.Length; n++) walls[Track.Folded(track[n])] = edits.FittingAt(id, track[n].X, track[n].Row);
        }
        Machine[] machines = [.. lands.Machines.In(id).Where(m => walls.ContainsKey(m.Motion.At))];
        foreach (var machine in machines)
        {
            foreach (var (off, tile) in machine.Pieces) if (tile.IsChest() || off == Machine.First) spilled.AddRange(chests.BreakOff(machine.Number, off));
            lands.Remove(machine.Number);
            machine.Motion = machine.Motion.Stopped;
        }
        foreach (var (at, fitting) in walls)
        {
            if (fitting.Part is Part.Burner or Part.Grinder) spilled.AddRange(chests.Break(id, at));
            edits.Fit(id, at.X, at.Row, default);
        }
        foreach (var (at, _) in squares) edits.Clear(id, at);
        edits.Add(id, new Relic(Relic.First, squares, [.. walls.Select(w => (w.Key, w.Value))], machines));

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
        if (Mend.BuildingsOn(land, lands).FirstOrDefault(b => b.Corner == mend.At && b.Wear == mend.Step) is not { } building) return null;
        var over = new List<(Item, int)>();
        if (building.Relic is { } relic) PutBack(id, relic, over);
        else foreach (var (at, _) in building.Placed.ToArray()) edits.Renew(id, at);
        lands.Overhaul(id);
        return over;
    }

    private void PutBack(DimensionId id, Relic relic, List<(Item Item, int Count)> over)
    {
        edits.Remove(id, relic);
        foreach (var (at, tile) in relic.Squares)
        {
            var stands = edits.At(id, at.X, at.Row) ?? Tile.Air;
            var isTaken = Relic.Outlasts(stands) || lands.CarriedAt(id, at) is not null;
            if ((isTaken ? tile : stands) is var left && !left.IsOpen() && (isTaken || left != tile)) over.Add((left.Yield(), 1));
            if (!isTaken) edits.Record(id, at.X, at.Row, tile);
        }
        foreach (var (at, fitting) in relic.Fittings)
        {
            var hangs = edits.FittingAt(id, at.X, at.Row);
            if (hangs.HasWire && fitting.HasWire) over.Add((Part.Wire, 1));
            if (hangs.HasWall && fitting.HasWall) over.Add((Part.BackWall, 1));
            // A part that somebody has put up since may have something hanging from it.
            var isTaken = hangs.Part != Part.None;
            if (isTaken && fitting.Part != Part.None) over.Add((fitting.Part.Yield(), 1));
            edits.Fit(id, at.X, at.Row, (isTaken ? hangs : fitting).Wire(hangs.HasWire || fitting.HasWire).Wall(hangs.HasWall || fitting.HasWall));
        }
        lands.Rework(id);
        foreach (var machine in relic.Machines)
            if (HasRoom(machine)) lands.Put(Machine.From(lands.Machines.NextNumber, machine.Kind, id, machine.IsUpright, machine.Motion, machine.Pieces.Select(p => (p.Key, p.Value)).ToArray())!);
            else over.AddRange(machine.Pieces.Values.Select(p => ((Item)p.Yield(), 1)));
    }

    /// <summary>Whether something that ran on what has just been put back can run there again.</summary>
    private bool HasRoom(Machine machine)
    {
        var (id, at, layout) = (machine.Dimension, machine.Motion.At, lands.LayoutOf(machine.Dimension));
        return layout.PartAt(at.X, at.Row) == Machine.PartFor(machine.Kind) && lands.Machines.In(id).All(m => m.RunsOnTrack || m.Motion.At != at)
            && machine.Pieces.Keys.Select(p => machine.SquareOf(p, layout)).All(s => s.Row is > 0 and < Column.Height && (!machine.IsShown || lands.At(id, s.X)[s.Row].IsOpen()));
    }
}
