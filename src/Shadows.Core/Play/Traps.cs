using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>What a trap is at. Sent as a byte.</summary>
public enum TrapPhase : byte
{
    /// <summary>Something has set it off, and it can be heard and seen that it has.</summary>
    Stirring,
    /// <summary>It is doing what it was made to do.</summary>
    Sprung,
    /// <summary>It has done it, and is on its way back to where it was.</summary>
    Spent,
}

/// <summary>A trap that is at anything at all.</summary>
/// <param name="Share">How much of that is over, from 0 to 1.</param>
public readonly record struct Snare(DimensionId Dimension, Spot At, TrapPhase Phase, float Share)
{
    /// <summary>How many squares high fire comes up out of a vent.</summary>
    public const int Flames = 5;
}

/// <summary>
/// The traps in every ruin. Whoever built those is long gone, but not what they left to keep others out. Each waits
/// until somebody is where it wants them, gives a moment's warning, strikes, and is ready again soon after. So any of them
/// can be got past by whoever looks where they are going, over and over, and none by anyone who doesn't.
///
/// They hurt people and nothing else. Whoever has a pick can take one to pieces (<see cref="Tiles.IsTrap"/>).
/// </summary>
internal sealed class Traps(Lands lands, Missiles missiles)
{
    /// <summary>Columns from one end of a ruin that somebody has to be within for any of its traps to matter.</summary>
    private const int Beside = 4;
    /// <summary>How far off a dart thrower sees, and how fast a dart is.</summary>
    private const int Sees = 18;
    private const double DartSpeed = 26;
    /// <summary>How high a stone can be and still be waiting for somebody.</summary>
    private const int Overhead = 14;
    /// <summary>How near to a vent anyone has to be for the fire to start.</summary>
    private const double Warms = 4.5;

    private readonly Dictionary<(DimensionId Id, Spot At), Working> _working = [];

    private sealed class Working(Tile kind, int way)
    {
        public Tile Kind => kind;
        /// <summary>For a dart, which way it goes.</summary>
        public int Way => way;
        public TrapPhase Phase { get; set; }
        public double Time { get; set; }
    }

    /// <summary>Every trap that is at anything.</summary>
    public IEnumerable<Snare> All => _working.Count == 0 ? Array.Empty<Snare>() : _working.Select(w => new Snare(w.Key.Id, w.Key.At, w.Value.Phase, (float)Math.Clamp(w.Value.Time / Lasts(w.Value.Kind, w.Value.Phase), 0, 1)));

    public void Clear() => _working.Clear();

    public void Step(IReadOnlyCollection<Journey> people, double dt)
    {
        foreach (var person in people)
        {
            if (person.Fallen > 0) continue;
            foreach (var site in lands.Sites.In(person.Here))
            {
                if (!site.IsNear(person.Body.Column, (int)person.Body.Feet, Beside)) continue;
                foreach (var at in site.Traps)
                    if (!_working.ContainsKey((site.Dimension, at)) && lands.At(site.Dimension, at.X)[at.Row] is var kind && kind.IsTrap() && WayTo(person.Body, site.Dimension, at, kind) is { } way) _working[(site.Dimension, at)] = new Working(kind, way);
            }
        }
        if (_working.Count == 0) return;
        foreach (var ((id, at), trap) in _working.ToArray())
        {
            // Somebody has taken it apart while it was at it.
            if (lands.At(id, at.X)[at.Row] != trap.Kind)
            {
                _working.Remove((id, at));
                continue;
            }
            trap.Time += dt;
            if (trap.Phase == TrapPhase.Sprung) Strike(id, at, trap.Kind, people);
            if (trap.Time < Lasts(trap.Kind, trap.Phase)) continue;
            if (trap.Phase == TrapPhase.Spent)
            {
                _working.Remove((id, at));
                continue;
            }
            (trap.Phase, trap.Time) = (trap.Phase + 1, 0);
            if (trap.Phase != TrapPhase.Sprung) continue;
            var fierce = Bestiary.Fierceness(id);
            if (trap.Kind == Tile.DartThrower) missiles.Launch(MissileKind.Dart, id, at.X + 0.5 + trap.Way * 0.7, at.Row + 0.5, trap.Way * DartSpeed, 0, 13 * fierce, new Foe(Trap: trap.Kind));
            if (trap.Kind == Tile.LooseStone) missiles.Launch(MissileKind.Rock, id, at.X + 0.5, at.Row + 1.1, 0, 2, 26 * fierce, new Foe(Trap: trap.Kind));
        }
    }

    /// <summary>Seconds that a trap is at each thing it does.</summary>
    private static double Lasts(Tile kind, TrapPhase phase) => (kind, phase) switch
    {
        (Tile.Spikes, TrapPhase.Stirring) => 0.4,
        (Tile.Spikes, TrapPhase.Sprung) => 0.9,
        (Tile.Spikes, _) => 0.7,
        (Tile.DartThrower, TrapPhase.Stirring) => 0.35,
        (Tile.DartThrower, TrapPhase.Sprung) => 0.15,
        (Tile.DartThrower, _) => 1.5,
        (Tile.FireVent, TrapPhase.Stirring) => 0.7,
        (Tile.FireVent, TrapPhase.Sprung) => 1.2,
        (Tile.FireVent, _) => 1.4,
        (_, TrapPhase.Stirring) => 0.45,
        (_, TrapPhase.Sprung) => 0.15,
        // Another takes its place.
        _ => 4,
    };

    /// <summary>Which way somebody is from a trap that is waiting for just that, or null if they are nowhere it wants them.</summary>
    private int? WayTo(Body body, DimensionId id, Spot at, Tile kind)
    {
        var (dx, head) = (Land.Between(at.X + 0.5, body.X), body.Feet - body.Build.Height);
        var way = dx < 0 ? -1 : 1;
        switch (kind)
        {
            case Tile.Spikes: return Math.Abs(dx) < 0.5 + body.Build.HalfWidth && body.Feet > at.Row - 0.1 && body.Feet <= at.Row + 0.01 ? way : null;
            case Tile.FireVent: return Math.Abs(dx) < Warms && body.Feet > at.Row - Snare.Flames && body.Feet <= at.Row + 0.5 ? way : null;
            case Tile.DartThrower:
                if (Math.Abs(dx) > Sees || at.Row + 0.5 < head || at.Row + 0.5 > body.Feet) return null;
                for (var n = 1; n < Math.Abs(dx) - body.Build.HalfWidth; n++) if (lands.At(id, at.X + way * n)[at.Row].IsSolid()) return null;
                return way;
            default:
                if (Math.Abs(dx) > 1.1 || head < at.Row + 0.9 || head > at.Row + Overhead) return null;
                for (var row = at.Row + 1; row < head; row++) if (lands.At(id, at.X)[row].IsSolid()) return null;
                return way;
        }
    }

    /// <summary>Spikes and fire hurt whoever is where they are for as long as they are there.</summary>
    private static void Strike(DimensionId id, Spot at, Tile kind, IReadOnlyCollection<Journey> people)
    {
        if (kind is not (Tile.Spikes or Tile.FireVent)) return;
        var (tall, harm) = kind == Tile.Spikes ? (1.0, 18) : (Snare.Flames, 15);
        foreach (var person in people)
        {
            var (body, dx) = (person.Body, Land.Between(at.X + 0.5, person.Body.X));
            if (person.Here == id && person.Fallen <= 0 && Math.Abs(dx) < 0.45 + body.Build.HalfWidth && body.Feet > at.Row - tall && body.Feet - body.Build.Height < at.Row) person.Hurt(harm * Bestiary.Fierceness(id), dx < 0 ? -1 : 1, new Foe(Trap: kind));
        }
    }
}
