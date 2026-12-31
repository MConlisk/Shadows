using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

/// <summary>
/// Track from one end to the other. It never forks and never closes on itself, so there are only ever two ways to go.
/// It begins at its top, or its western end if it is all on a level or on the ground, so everyone agrees which way is which.
/// </summary>
public sealed class Track
{
    private static readonly (int X, int Row)[] OnWalls = [(0, -1), (0, 1), (-1, 0), (1, 0)];
    /// <summary>Over the ground it can go up or down a step.</summary>
    private static readonly (int X, int Row)[] OnGround = [(-1, 0), (-1, -1), (-1, 1), (1, 0), (1, -1), (1, 1)];

    private readonly Spot[] _squares;
    private readonly Dictionary<Spot, int> _places = [];

    private Track(IEnumerable<Spot> squares)
    {
        _squares = [.. squares];
        for (var n = 0; n < _squares.Length; n++) _places[Folded(_squares[n])] = n;
    }

    public int Length => _squares.Length;

    /// <summary>Its squares in order. Columns run on past the seam of the world, so that each is beside the last.</summary>
    public Spot this[int place] => _squares[place];

    /// <summary>How far along a square is, or less than nothing if this doesn't run through it.</summary>
    public int PlaceOf(Spot at) => _places.GetValueOrDefault(Folded(at), -1);

    /// <summary>All the track that runs through a square, or null if there is none there.</summary>
    internal static Track? Through(Func<int, int, Part> partAt, Spot at)
    {
        var kind = partAt(at.X, at.Row);
        if (!kind.IsTrack()) return null;
        var seen = new HashSet<Spot> { Folded(at) };
        var (one, other) = (Follow(at), Follow(at));
        one.Reverse();
        Spot[] all = [.. one, at, .. other];
        var (first, last) = (all[0], all[^1]);
        var isBackward = kind == Part.GroundTrack ? first.X > last.X : (first.Row, first.X).CompareTo((last.Row, last.X)) > 0;
        return new Track(isBackward ? all.Reverse() : all);

        List<Spot> Follow(Spot from)
        {
            var way = new List<Spot>();
            while (true)
            {
                Spot? next = null;
                foreach (var spot in Beside(kind, from))
                {
                    if (partAt(spot.X, spot.Row) != kind || !seen.Add(Folded(spot))) continue;
                    next = spot;
                    break;
                }
                if (next is not { } found) return way;
                way.Add(from = found);
            }
        }
    }

    /// <summary>
    /// Whether a piece more would leave a track with only two ways to go. Track that could go three ways would leave whatever
    /// runs on it to guess, and track that meets itself has no end to stop at.
    /// </summary>
    internal static bool CanGoOn(Func<int, int, Part> partAt, Spot at, Part kind)
    {
        var beside = Beside(kind, at).Where(s => partAt(s.X, s.Row) == kind).ToArray();
        if (beside.Length == 0) return true;
        if (beside.Length > 2 || beside.Any(s => Beside(kind, s).Count(n => partAt(n.X, n.Row) == kind) > 1)) return false;
        // Over the ground it always goes on the way it was going, and never doubles back above or below itself.
        if (kind == Part.GroundTrack && beside.Any(s => Beside(kind, s).Any(n => n != at && n.X == at.X && partAt(n.X, n.Row) == kind))) return false;
        if (kind == Part.GroundTrack && beside.Length == 2 && beside[0].X == beside[1].X) return false;
        return beside.Length == 1 || Through(partAt, beside[0])!.PlaceOf(beside[1]) < 0;
    }

    internal static IEnumerable<Spot> Beside(Part kind, Spot at) => (kind == Part.GroundTrack ? OnGround : OnWalls).Select(o => new Spot(at.X + o.X, at.Row + o.Row));

    internal static Spot Folded(Spot at) => at with { X = Land.Around(at.X) };
}
