using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>Why something that runs by itself doesn't, where it is.</summary>
public enum Idle : byte
{
    /// <summary>It does. For a coal burner, nothing about the place is in its way.</summary>
    None,
    /// <summary>Something is over it, and keeps the wind or the sun off.</summary>
    Covered,
    /// <summary>There is no wind this near the ground.</summary>
    TooLow,
    /// <summary>The sun never comes up in this dimension.</summary>
    TooDark,
    /// <summary>It isn't in water, or beside any.</summary>
    Dry,
    /// <summary>No windmill is going round on its wire.</summary>
    Still,
}

/// <summary>What everything that runs takes to run.</summary>
public static class Upkeep
{
    /// <summary>What it takes to move an elevator, when a lamp takes 1.</summary>
    public const int Lift = 4;
    /// <summary>Seconds that one coal keeps a burner going, and squares that it takes a cart.</summary>
    public const int CoalTime = 120, CoalWay = 100;
    /// <summary>Squares above the ground before there is wind enough for a generator. A windmill makes do with less, being so much bigger.</summary>
    public const int Windy = 5;
    /// <summary>Seconds that one block of a windmill's sails would take to grind something once.</summary>
    public const int Toil = 24;
}

/// <summary>
/// Runs whatever makes power and whatever uses it up. Only a host has any of this. What everyone can see of it is whether a
/// generator or a grinder is running, which is kept with the part itself: from that, and what is wired to what, anyone can
/// work out which lamps are lit.
///
/// Wind, sun and water cost nothing, so a coal burner only burns while they don't make enough. Nothing is burnt in a
/// dimension with nobody in it.
/// </summary>
internal sealed class Engines(Lands lands, ChestBook chests)
{
    /// <summary>Seconds between one look at all of it and the next.</summary>
    private const double Often = 0.5;

    /// <summary>Seconds left in the coal that is burning, how far along each grinder is with what is in it, and squares left in what each cart has burnt.</summary>
    private readonly Dictionary<(DimensionId Id, Spot At), double> _embers = [], _ground = [];
    private readonly Dictionary<int, int> _steam = [];
    private double _since;

    /// <summary>Whether a generator can run where it is, or a grinder has anything to drive it, and why not. Asks nothing that a guest doesn't know.</summary>
    public static Idle WhyIdle(Lands lands, DimensionId id, Spot at, Part part)
    {
        var column = lands.At(id, at.X);
        return part switch
        {
            Part.WindGenerator => !IsUnderSky(column, at.Row, t => t.IsSolid()) ? Idle.Covered : at.Row > column.Surface - Upkeep.Windy ? Idle.TooLow : Idle.None,
            Part.SolarPanel => !IsUnderSky(column, at.Row, t => t.IsDark()) ? Idle.Covered : Sun.IsUp(id) ? Idle.None : Idle.TooDark,
            Part.WaterWheel => IsWet(lands, id, at) ? Idle.None : Idle.Dry,
            Part.Grinder => lands.LayoutOf(id).CircuitAt(at) is { } circuit && SailsOn(lands, id, circuit) > 0 ? Idle.None : Idle.Still,
            _ => Idle.None,
        };
    }

    /// <summary>One tick. Hardly any of them have anything to do.</summary>
    /// <param name="peopled">Every dimension with somebody in it.</param>
    public void Step(IEnumerable<DimensionId> peopled, double dt)
    {
        if ((_since += dt) < Often) return;
        var (passed, here) = (_since, peopled.Distinct().ToArray());
        _since = 0;
        foreach (var id in here) Tend(id, passed);
        Mill(here, passed);
    }

    /// <summary>Has every generator in a dimension run that can and should. This is also what to do when something there has just been switched on.</summary>
    /// <param name="dt">How long whatever burns has been burning since the last time.</param>
    public void Tend(DimensionId id, double dt = 0)
    {
        var layout = lands.LayoutOf(id);
        foreach (var mains in layout.AllMains)
        {
            var burners = mains.Generators.Where(g => layout.PartAt(g.X, g.Row) == Part.Burner).ToArray();
            foreach (var at in mains.Generators.Except(burners)) Switch(id, at, WhyIdle(lands, id, at, layout.PartAt(at.X, at.Row)) == Idle.None);
            var lacks = layout.PowerOf(mains).Asked + LiftedBy(id, mains) - mains.Generators.Except(burners).Sum(g => Gives(id, g));
            foreach (var at in burners)
            {
                var burns = lacks > 0 && TryBurn(id, at, dt);
                Switch(id, at, burns);
                if (burns) lacks -= Part.Burner.Power();
            }
        }
    }

    /// <summary>What keeps an elevator from setting off, if anything does. It can draw on any wire that its track crosses.</summary>
    public Notice? WhyNoLift(Machine lift, Track track)
    {
        // One that is already on its way has all it needs.
        if (!lift.IsSettled) return null;
        var layout = lands.LayoutOf(lift.Dimension);
        Mains[] mains = [.. Enumerable.Range(0, track.Length).Select(n => layout.CircuitAt(track[n])?.Mains).OfType<Mains>().Distinct()];
        if (mains.Length == 0) return new(NoticeKind.NoPower, A: 0);
        var most = mains.Max(m => CanGive(lift.Dimension, m));
        if (most == 0) return new(NoticeKind.NoPower, A: 1);
        return mains.Any(m => CanGive(lift.Dimension, m) - layout.PowerOf(m).Asked - LiftedBy(lift.Dimension, m) >= Upkeep.Lift) ? null : new(NoticeKind.NoPower, A: 2, B: most);
    }

    /// <summary>What keeps the lamps on a wire dark when it is switched on, if there are any and something does.</summary>
    public Notice? WhyDark(DimensionId id, Circuit circuit)
    {
        var layout = lands.LayoutOf(id);
        if (layout.LampsOn(circuit).All(layout.IsLit)) return null;
        var most = circuit.Mains is { } mains ? CanGive(id, mains) : 0;
        return new(NoticeKind.NoPower, A: circuit.Mains is null ? 0 : most == 0 ? 1 : 2, B: most);
    }

    /// <summary>Burns what it takes for a cart to go so many squares further, or fewer, than it has paid for. If it hasn't that much, says how much more it needs.</summary>
    public Notice? Stoke(Machine cart, int squares)
    {
        var steam = _steam.GetValueOrDefault(cart.Number) - squares;
        var coal = steam >= 0 ? 0 : (Upkeep.CoalWay - 1 - steam) / Upkeep.CoalWay;
        var fuel = chests.FuelOf(cart);
        if (coal > 0 && fuel?.TryTake(Tile.Coal, coal) != true) return new(NoticeKind.NoFuel, A: coal - (fuel?.Holds.GetValueOrDefault(Tile.Coal) ?? 0));
        _steam[cart.Number] = steam + coal * Upkeep.CoalWay;
        return null;
    }

    /// <summary>Whatever is in every grinder that a windmill is turning gets ground, a load at a time. The wind blows whether or not there is anyone to see it.</summary>
    private void Mill(DimensionId[] peopled, double dt)
    {
        var turning = new HashSet<(DimensionId, Spot)>();
        foreach (var id in lands.Machines.All.Where(m => m is { Kind: MachineKind.Wheel, IsSettled: false }).Select(m => m.Dimension).Distinct().ToArray())
        {
            var layout = lands.LayoutOf(id);
            foreach (var circuit in layout.Grinders.Select(layout.CircuitAt).OfType<Circuit>().Distinct())
            {
                var (sails, grinders) = (SailsOn(lands, id, circuit), circuit.Parts.Where(p => layout.PartAt(p.X, p.Row) == Part.Grinder).ToArray());
                foreach (var at in grinders)
                    if (sails > 0 && TryGrind(id, at, dt * sails / grinders.Length)) turning.Add((id, at));
            }
        }
        foreach (var id in peopled.Concat(turning.Select(t => t.Item1)).Distinct()) foreach (var at in lands.LayoutOf(id).Grinders) Switch(id, at, turning.Contains((id, at)));
    }

    /// <summary>False if there is nothing in it to grind, or nowhere for what is ground to go.</summary>
    private bool TryGrind(DimensionId id, Spot at, double work)
    {
        var share = _ground.GetValueOrDefault((id, at)) + work / Upkeep.Toil;
        while (Load() is var (chest, load))
        {
            if (share < 1)
            {
                _ground[(id, at)] = share;
                return true;
            }
            share--;
            chest.TryTake(load.Raw, load.Takes);
            chest.Add(load.Makes, load.Count);
        }
        _ground.Remove((id, at));
        return false;

        (Chest Chest, Grinding Load)? Load() => chests.Find(id, at) is { } chest && Grinding.All.FirstOrDefault(g => chest.Holds.GetValueOrDefault(g.Raw) >= g.Takes && chest.RoomFor(g.Makes) >= g.Count) is { } load ? (chest, load) : null;
    }

    /// <summary>Goes on burning what is alight, or takes another coal. False if there is none.</summary>
    private bool TryBurn(DimensionId id, Spot at, double dt)
    {
        var left = _embers.GetValueOrDefault((id, at)) - dt;
        if (left <= 0)
        {
            if (chests.Find(id, at)?.TryTake(Tile.Coal, 1) != true)
            {
                _embers.Remove((id, at));
                return false;
            }
            left += Upkeep.CoalTime;
        }
        _embers[(id, at)] = left;
        return true;
    }

    private void Switch(DimensionId id, Spot at, bool on)
    {
        if (lands.At(id, at.X).FittingAt(at.Row) is var fitting && fitting.IsOn != on) lands.Fit(id, at.X, at.Row, fitting.Switch(on));
    }

    /// <summary>What a generator is making now.</summary>
    private int Gives(DimensionId id, Spot at) => lands.At(id, at.X).FittingAt(at.Row) is { IsOn: true } fitting ? fitting.Part.Power() : 0;

    /// <summary>What some generators could make between them, if all were needed.</summary>
    private int CanGive(DimensionId id, Mains mains) => mains.Generators.Sum(at => lands.LayoutOf(id).PartAt(at.X, at.Row) is var part
        && (part == Part.Burner ? _embers.ContainsKey((id, at)) || chests.Find(id, at)?.Holds.ContainsKey(Tile.Coal) == true : WhyIdle(lands, id, at, part) == Idle.None) ? part.Power() : 0);

    /// <summary>What every elevator takes that is on its way along a track these wires cross.</summary>
    private int LiftedBy(DimensionId id, Mains mains)
    {
        var layout = lands.LayoutOf(id);
        return Upkeep.Lift * lands.Machines.In(id).Count(m => m is { Kind: MachineKind.Platform, IsSettled: false } && layout.TrackThrough(m.Motion.At) is { } track
            && Enumerable.Range(0, track.Length).Any(n => layout.CircuitAt(track[n])?.Mains == mains));
    }

    /// <summary>How many blocks the wind has hold of on some wire: all but the middle one of every windmill that is going round in the open.</summary>
    private static int SailsOn(Lands lands, DimensionId id, Circuit circuit)
    {
        var layout = lands.LayoutOf(id);
        var sails = 0;
        foreach (var m in lands.Machines.In(id))
            if (m is { Kind: MachineKind.Wheel, IsSettled: false, Motion.IsTurned: true } && layout.CircuitAt(m.Motion.At) == circuit
                && lands.At(id, m.Motion.At.X) is var column && m.Motion.At.Row < column.Surface && IsUnderSky(column, m.Motion.At.Row, t => t.IsSolid())) sails += m.Pieces.Count - 1;
        return sails;
    }

    /// <summary>Nothing stands over a square that stops the wind, or the light. What only moves by is no matter.</summary>
    private static bool IsUnderSky(Column column, int row, Func<Tile, bool> stops)
    {
        for (var above = row - 1; above >= 0; above--) if (stops(column[above]) && !column.IsCarried(above)) return false;
        return true;
    }

    private static bool IsWet(Lands lands, DimensionId id, Spot at) =>
        lands.At(id, at.X)[at.Row] == Tile.Water || lands.At(id, at.X - 1)[at.Row] == Tile.Water || lands.At(id, at.X + 1)[at.Row] == Tile.Water
        || lands.At(id, at.X)[at.Row - 1] == Tile.Water || lands.At(id, at.X)[at.Row + 1] == Tile.Water;
}
