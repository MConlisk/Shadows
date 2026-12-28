using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

/// <summary>Wire that all joins, and what it runs to.</summary>
public sealed class Circuit
{
    internal Circuit() { }

    public List<Spot> Squares { get; } = [];
    /// <summary>Everything but bare wire: each part that shares a square with it.</summary>
    public List<Spot> Parts { get; } = [];
}

/// <summary>
/// How the parts in one dimension hang together: which wires meet, and which track runs on from which. It is worked out
/// from what is on the walls and never stored, so everyone who knows what is on the walls agrees about it.
/// </summary>
public sealed class Layout
{
    private readonly EditBook _edits;
    private readonly DimensionId _id;
    private readonly Dictionary<Spot, Circuit> _circuits = [];
    private readonly Dictionary<Spot, Track> _tracks = [];
    private readonly List<Spot> _detectors = [];

    internal Layout(EditBook edits, DimensionId id)
    {
        (_edits, _id) = (edits, id);
        var wired = new HashSet<Spot>();
        // In order, or what is worked out would hang on the order things were put up in.
        foreach (var (x, row, fitting) in edits.FittingsIn(id).OrderBy(f => (f.X, f.Row)))
        {
            if (fitting.HasWire) wired.Add(new Spot(x, row));
            if (fitting.Part.IsDetector()) _detectors.Add(new Spot(x, row));
        }
        foreach (var start in wired)
        {
            if (_circuits.ContainsKey(start)) continue;
            var circuit = _circuits[start] = new Circuit();
            var queue = new Queue<Spot>([start]);
            while (queue.TryDequeue(out var at))
            {
                circuit.Squares.Add(at);
                if (PartAt(at.X, at.Row) != Part.None) circuit.Parts.Add(at);
                foreach (var next in new[] { at with { X = Land.Around(at.X - 1) }, at with { X = Land.Around(at.X + 1) }, at with { Row = at.Row - 1 }, at with { Row = at.Row + 1 } })
                    if (wired.Contains(next) && _circuits.TryAdd(next, circuit)) queue.Enqueue(next);
            }
        }
    }

    internal IReadOnlyList<Spot> Detectors => _detectors;

    /// <summary>The wire in a square and all that joins it.</summary>
    public Circuit? CircuitAt(Spot at) => _circuits.GetValueOrDefault(Track.Folded(at));

    /// <summary>
    /// Whether something in a square is set off. Every button on the wire turns it on if it was off and off if it was
    /// on, like the switches at the top and the bottom of a stair. So does the first detector that notices anything.
    /// </summary>
    public bool IsOn(Spot at)
    {
        if (CircuitAt(at) is not { } circuit) return false;
        var (on, noticed) = (false, false);
        foreach (var spot in circuit.Parts)
        {
            var fitting = _edits.FittingAt(_id, spot.X, spot.Row);
            if (!fitting.IsOn) continue;
            if (fitting.Part == Part.Button) on = !on;
            else noticed = true;
        }
        return on != noticed;
    }

    /// <summary>All the track that runs through a square.</summary>
    public Track? TrackThrough(Spot at)
    {
        at = Track.Folded(at);
        if (_tracks.TryGetValue(at, out var known)) return known;
        if (Track.Through(PartAt, at) is not { } track) return null;
        for (var n = 0; n < track.Length; n++) _tracks[Track.Folded(track[n])] = track;
        return track;
    }

    internal Part PartAt(int x, int row) => _edits.FittingAt(_id, x, row).Part;
}
