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
    /// <summary>Where its power comes from, or null if no generator touches it.</summary>
    public Mains? Mains { get; internal set; }
    /// <summary>Whether it was on when that was last worked out, and what the count of changes was then.</summary>
    internal (int At, bool IsOn)? Known { get; set; }
}

/// <summary>
/// Wires that share their power. A generator feeds every wire that runs through its square or touches it from outside, so
/// one can feed several that each have a button of their own.
/// </summary>
public sealed class Mains
{
    internal Mains() { }

    public List<Circuit> Circuits { get; } = [];
    public List<Spot> Generators { get; } = [];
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
    private readonly List<Spot> _detectors = [], _grinders = [];
    private readonly List<Mains> _mains = [];
    private readonly HashSet<Spot> _lit = [];
    private int? _litAt;

    internal Layout(EditBook edits, DimensionId id)
    {
        (_edits, _id) = (edits, id);
        var (wired, generators) = (new HashSet<Spot>(), new List<Spot>());
        // In order, or what is worked out would hang on the order things were put up in.
        foreach (var (x, row, fitting) in edits.FittingsIn(id).OrderBy(f => (f.X, f.Row)))
        {
            if (fitting.HasWire) wired.Add(new Spot(x, row));
            if (fitting.Part.IsDetector()) _detectors.Add(new Spot(x, row));
            if (fitting.Part.IsGenerator()) generators.Add(new Spot(x, row));
            if (fitting.Part == Part.Grinder) _grinders.Add(new Spot(x, row));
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
                foreach (var next in Beside(at))
                    if (wired.Contains(next) && _circuits.TryAdd(next, circuit)) queue.Enqueue(next);
            }
        }
        foreach (var at in generators) Connect(at);
    }

    internal IReadOnlyList<Spot> Detectors => _detectors;
    internal IReadOnlyList<Spot> Grinders => _grinders;
    internal IReadOnlyList<Mains> AllMains => _mains;

    /// <summary>The wire in a square and all that joins it.</summary>
    public Circuit? CircuitAt(Spot at) => _circuits.GetValueOrDefault(Track.Folded(at));

    /// <summary>
    /// Whether something in a square is set off. Every button on the wire turns it on if it was off and off if it was
    /// on, like the switches at the top and the bottom of a stair. So does the first detector that notices anything.
    /// </summary>
    public bool IsOn(Spot at) => CircuitAt(at) is { } circuit && IsOn(circuit);

    private bool IsOn(Circuit circuit)
    {
        // Everything on a wire asks this every tick. Going through all of it each time, a long wire would hold up the world.
        if (circuit.Known is { } known && known.At == _edits.Changes) return known.IsOn;
        var (on, noticed) = (false, false);
        foreach (var spot in circuit.Parts)
        {
            var fitting = _edits.FittingAt(_id, spot.X, spot.Row);
            if (!fitting.IsOn) continue;
            if (fitting.Part == Part.Button) on = !on;
            else if (fitting.Part.IsDetector()) noticed = true;
        }
        circuit.Known = (_edits.Changes, on != noticed);
        return on != noticed;
    }

    /// <summary>The generators that have anything to do with a square, and all they feed.</summary>
    public Mains? MainsAt(Spot at)
    {
        if (CircuitAt(at)?.Mains is { } mains) return mains;
        at = Track.Folded(at);
        foreach (var each in _mains) if (each.Generators.Contains(at)) return each;
        return null;
    }

    /// <summary>What is being made on some wires, and what all the lamps on them that are switched on would take.</summary>
    public (int Made, int Asked) PowerOf(Mains mains)
    {
        var (made, asked) = (0, 0);
        foreach (var g in mains.Generators)
            if (_edits.FittingAt(_id, g.X, g.Row) is { IsOn: true } running) made += running.Part.Power();
        foreach (var circuit in mains.Circuits)
        {
            if (HasSwitch(circuit) && !IsOn(circuit)) continue;
            foreach (var spot in circuit.Squares) if (_edits.At(_id, spot.X, spot.Row) == Tile.Lamp) asked++;
        }
        return (made, asked);
    }

    /// <summary>Every lamp on a wire, if it is switched on. With nothing on the wire to switch it, it always is.</summary>
    internal IEnumerable<Spot> LampsOn(Circuit circuit)
    {
        if (HasSwitch(circuit) && !IsOn(circuit)) return [];
        return Lamps(circuit);
    }

    private IEnumerable<Spot> Lamps(Circuit circuit)
    {
        foreach (var spot in circuit.Squares) if (_edits.At(_id, spot.X, spot.Row) == Tile.Lamp) yield return spot;
    }

    private bool HasSwitch(Circuit circuit)
    {
        foreach (var spot in circuit.Parts) if (PartAt(spot.X, spot.Row).IsSwitch()) return true;
        return false;
    }

    /// <summary>Whether a lamp with a wire behind it is switched on, and there is power enough to come as far as it. Where there isn't, some shine and the rest stay dark.</summary>
    public bool IsLit(Spot lamp)
    {
        // Asked over and over, and nothing about it changes but when something is put up, taken down or set off.
        if (_litAt != _edits.Changes)
        {
            _litAt = _edits.Changes;
            _lit.Clear();
            foreach (var mains in _mains)
            {
                var left = PowerOf(mains).Made;
                if (left <= 0) continue;
                foreach (var circuit in mains.Circuits)
                {
                    if (HasSwitch(circuit) && !IsOn(circuit)) continue;
                    foreach (var spot in circuit.Squares)
                    {
                        if (_edits.At(_id, spot.X, spot.Row) != Tile.Lamp || !_lit.Add(spot)) continue;
                        if (--left == 0) break;
                    }
                    if (left == 0) break;
                }
            }
        }
        return _lit.Contains(Track.Folded(lamp));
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

    /// <summary>Joins a generator to every wire that touches it, and so to whatever else feeds any of them.</summary>
    private void Connect(Spot generator)
    {
        Circuit[] fed = [.. Beside(generator).Prepend(generator).Select(CircuitAt).OfType<Circuit>().Distinct()];
        Mains[] joined = [.. fed.Select(c => c.Mains).OfType<Mains>().Distinct()];
        var mains = joined.FirstOrDefault();
        if (mains is null) _mains.Add(mains = new Mains());
        foreach (var other in joined.Skip(1))
        {
            _mains.Remove(other);
            mains.Generators.AddRange(other.Generators);
            foreach (var circuit in other.Circuits) Feed(circuit);
        }
        mains.Generators.Add(generator);
        foreach (var circuit in fed) if (circuit.Mains is null) Feed(circuit);

        void Feed(Circuit circuit)
        {
            circuit.Mains = mains;
            mains.Circuits.Add(circuit);
        }
    }

    private static Spot[] Beside(Spot at) => [at with { X = Land.Around(at.X - 1) }, at with { X = Land.Around(at.X + 1) }, at with { Row = at.Row - 1 }, at with { Row = at.Row + 1 }];
}
