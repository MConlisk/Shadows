using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>
/// A room on claimed land that somebody passing through would stay in: shut in on every side, with a door, a lamp, and
/// space to turn round. Nobody marks one out. It is found by looking behind every door there is.
/// </summary>
internal sealed class Lodging
{
    /// <summary>Squares of air in it. A cupboard isn't a room, and neither is a whole mountain with a door on it.</summary>
    public const int Least = 24, Most = 500;
    /// <summary>As wide and as tall as it must be somewhere.</summary>
    public const int Wide = 6, Tall = 4;

    private readonly HashSet<Spot> _squares;

    private Lodging(Stronghold land, HashSet<Spot> squares, Spot stand) => (Land, _squares, Stand) = (land, squares, stand);

    public Stronghold Land { get; }
    /// <summary>Where they would stand: the square their feet are in.</summary>
    public Spot Stand { get; }

    public bool Holds(Spot spot) => _squares.Contains(spot);

    /// <summary>Every one there is on some land.</summary>
    public static IEnumerable<Lodging> On(Stronghold land, Lands lands, EditBook edits)
    {
        var seen = new HashSet<Spot>();
        // In order, so that it is the same room that is found first every time.
        foreach (var (x, row, _) in edits.In(land.Dimension).Where(e => e.Tile == Tile.Door && land.Covers(e.X)).OrderBy(e => (e.X, e.Row)).ToArray())
            foreach (var beside in new[] { x - 1, x + 1 })
                if (Behind(new Spot(beside, row), land, lands, seen) is { } room) yield return room;
    }

    private static Lodging? Behind(Spot start, Stronghold land, Lands lands, HashSet<Spot> seen)
    {
        Tile At(Spot s) => lands.At(land.Dimension, s.X)[s.Row];
        if (At(start).IsSolid() || !seen.Add(Track.Folded(start))) return null;
        var (squares, waiting) = (new HashSet<Spot> { start }, new Queue<Spot>([start]));
        var (hasLamp, isShut) = (false, true);
        while (waiting.TryDequeue(out var at))
        {
            var tile = At(at);
            hasLamp |= tile == Tile.Lamp;
            isShut &= tile != Tile.Water && land.Covers(at.X);
            foreach (var next in new[] { at with { X = at.X - 1 }, at with { X = at.X + 1 }, at with { Row = at.Row - 1 }, at with { Row = at.Row + 1 } })
            {
                if (next.Row is < 1 or >= Column.Height - 1 || At(next).IsSolid() || !squares.Add(next)) continue;
                seen.Add(Track.Folded(next));
                waiting.Enqueue(next);
            }
            if (squares.Count > Most || !isShut) return null;
        }
        var (west, east, top, bottom) = (squares.Min(s => s.X), squares.Max(s => s.X), squares.Min(s => s.Row), squares.Max(s => s.Row));
        if (!hasLamp || squares.Count < Least || east - west + 1 < Wide || bottom - top + 1 < Tall) return null;
        // Out of the way of anything that stands on the floor, and as near the middle as that leaves.
        var stands = squares.Where(s => At(s) == Tile.Air && At(s with { Row = s.Row + 1 }).IsSolid() && squares.Contains(s with { Row = s.Row - 1 }) && squares.Contains(s with { Row = s.Row - 2 })).ToArray();
        return stands.Length == 0 ? null : new Lodging(land, [.. squares.Select(Track.Folded)], Track.Folded(stands.MinBy(s => (Math.Abs(2 * s.X - west - east), -s.Row, s.X))));
    }
}
