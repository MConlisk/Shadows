using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

/// <summary>What was left behind in ruins to keep people out of them, and what comes through the air.</summary>
public class TrapTests
{
    private const double Tick = 1 / 60.0;

    /// <summary>Beside one trap of a kind, with somebody as near to it as they are asked to be.</summary>
    private static (Realm Realm, Traveller Who, Site Site, Spot Trap, List<Notice> Told) By(Tile kind, Func<Lands, Site, Spot, Spot?> stand)
    {
        var probe = Any.NewRealm();
        for (var n = 0; n < 40; n++)
        {
            if (probe.Lands.Sites.Somewhere(Town.Dimension, 6, 30, s => s.IsDeep, 40 + n) is not { } site) continue;
            foreach (var at in site.Traps)
            {
                if (probe.Lands.At(site.Dimension, at.X)[at.Row] != kind || stand(probe.Lands, site, at) is not { } there) continue;
                var realm = Any.NewRealm(site.Dimension, site.First - 30);
                // One at a time.
                foreach (var other in site.Traps) if (other != at && Math.Abs(other.X - at.X) < 30) realm.Lands.Change(site.Dimension, other.X, other.Row, Tile.Stone);
                var ash = Any.Enter(realm, "ash");
                ash.Journey.Body.State = new BodyState(there.X + 0.5, there.Row, 0, 0, true, 1);
                var told = new List<Notice>();
                realm.Told += (_, notice) => told.Add(notice);
                return (realm, ash, site, at, told);
            }
        }
        throw new InvalidOperationException($"There is no {kind} that anyone could stand by.");
    }

    /// <summary>Somewhere on the floor so many columns from a trap, if there is a clear way between.</summary>
    private static Func<Lands, Site, Spot, Spot?> Off(int columns, int down = 0) => (lands, site, at) =>
        Enumerable.Range(0, Math.Abs(columns) + 2).Select(n => columns < 0 ? -n : n).All(c => Enumerable.Range(1, 3).All(up => c == 0 && columns != 0 || !lands.At(site.Dimension, at.X + c)[at.Row + down - up].IsSolid())) && lands.At(site.Dimension, at.X + columns)[at.Row + down].IsSolid() ? new Spot(at.X + columns, at.Row + down) : null;

    private static void Run(Realm realm, Traveller who, double seconds, Action? each = null)
    {
        for (var n = 0; n < seconds * 60; n++)
        {
            realm.Act(who, new Intent());
            realm.Step(Tick);
            each?.Invoke();
        }
    }

    [Theory]
    [InlineData(Tile.Spikes)]
    [InlineData(Tile.FireVent)]
    public void A_trap_in_the_floor_gives_a_warning_then_strikes_and_then_does_it_again(Tile kind)
    {
        var (realm, ash, _, trap, _) = By(kind, Off(0));
        var full = ash.Journey.Health;
        var phases = new List<TrapPhase>();
        double? warned = null, hurt = null;
        var time = 0.0;
        Run(realm, ash, 2.2, () =>
        {
            time += Tick;
            // They stay where they are, whatever it does to them.
            ash.Journey.Body.State = new BodyState(trap.X + 0.5, trap.Row, 0, 0, true, 1);
            if (realm.SnaresAround(ash).Where(s => s.At == trap).Select(s => (TrapPhase?)s.Phase).FirstOrDefault() is not { } phase) return;
            if (phases.LastOrDefault((TrapPhase)99) != phase) phases.Add(phase);
            warned ??= time;
            if (ash.Journey.Health < full) hurt ??= time;
        });
        Assert.Equal([TrapPhase.Stirring, TrapPhase.Sprung, TrapPhase.Spent], phases.Take(3));
        Assert.True(hurt - warned > 0.3, $"warned at {warned:0.00} and hurt at {hurt:0.00}");
        // Once is a thing to be hurt by, and not the end of anybody who is well. Staying there is.
        Assert.InRange(ash.Journey.Health, full * 0.4, full * 0.95);
        var hasFallen = false;
        Run(realm, ash, 20, () =>
        {
            hasFallen |= ash.Journey.Fallen > 0;
            if (!hasFallen) ash.Journey.Body.State = new BodyState(trap.X + 0.5, trap.Row, 0, 0, true, 1);
        });
        Assert.True(hasFallen, "it only ever did it once");
    }

    [Theory]
    [InlineData(Tile.Spikes)]
    [InlineData(Tile.FireVent)]
    [InlineData(Tile.LooseStone)]
    [InlineData(Tile.DartThrower)]
    public void Whoever_gets_clear_when_they_are_warned_is_not_hurt(Tile kind)
    {
        var (realm, ash, site, trap, _) = kind switch
        {
            Tile.LooseStone => Under(),
            Tile.DartThrower => Before(),
            _ => By(kind, Off(0)),
        };
        var full = ash.Journey.Health;
        var isWarned = false;
        Run(realm, ash, 6, () =>
        {
            isWarned |= realm.SnaresAround(ash).Any(s => s.At == trap);
            if (isWarned) ash.Journey.Body.State = new BodyState(site.First - 40, site.Level - 20, 0, 0, true, 1);
        });
        Assert.True(isWarned, "it never stirred");
        Assert.Equal(full, ash.Journey.Health);
    }

    private static (Realm Realm, Traveller Who, Site Site, Spot Trap, List<Notice> Told) Under() => By(Tile.LooseStone, (lands, site, at) =>
    {
        var row = at.Row + 1;
        while (row < at.Row + 13 && !lands.At(site.Dimension, at.X)[row].IsSolid()) row++;
        return lands.At(site.Dimension, at.X)[row].IsSolid() && Enumerable.Range(1, 3).All(up => !lands.At(site.Dimension, at.X + 1)[row - up].IsSolid()) ? new Spot(at.X, row) : null;
    });

    private static (Realm Realm, Traveller Who, Site Site, Spot Trap, List<Notice> Told) Before()
    {
        for (var down = 1; down <= 3; down++)
            foreach (var off in new[] { -6, 6 })
                try { return By(Tile.DartThrower, Off(off, down)); } catch (InvalidOperationException) { }
        throw new InvalidOperationException("Nobody could stand in front of any of them.");
    }

    [Fact]
    public void Stones_come_down_on_whoever_is_under_them_and_darts_out_of_walls_at_whoever_is_in_front_of_them()
    {
        foreach (var (realm, ash, _, trap, told) in new[] { Under(), Before() })
        {
            var (stood, seen, full) = (ash.Journey.Body.State, new List<Flight>(), ash.Journey.Health);
            Run(realm, ash, 3, () =>
            {
                if (ash.Journey.Fallen <= 0) ash.Journey.Body.State = stood;
                seen.AddRange(realm.FlightsAround(ash));
            });
            Assert.NotEmpty(seen);
            Assert.True(ash.Journey.Health < full, "it missed somebody who stood still");
            Assert.Equal(realm.Lands.At(ash.Journey.Here, trap.X)[trap.Row], ash.Journey.Foe.Trap);
            // And if they stay there until they drop, they are told what it was.
            var kind = realm.Lands.At(ash.Journey.Here, trap.X)[trap.Row];
            Run(realm, ash, 60, () => { if (told.Count == 0) ash.Journey.Body.State = stood; });
            Assert.Contains(told, n => n.Kind == NoticeKind.Fell && n.B == (int)kind);
        }
    }

    [Fact]
    public void A_trap_that_has_been_taken_apart_does_nothing_and_leaves_something_worth_having()
    {
        foreach (var kind in new[] { Tile.Spikes, Tile.FireVent })
        {
            var (realm, ash, site, trap, _) = By(kind, Off(0));
            Assert.NotNull(kind.DigTime());
            Assert.NotEqual(Tile.Air, kind.Yield());
            realm.Lands.Change(site.Dimension, trap.X, trap.Row, Tile.Stone);
            var full = ash.Journey.Health;
            Run(realm, ash, 4);
            Assert.Equal(full, ash.Journey.Health);
        }
    }

    [Fact]
    public void An_arrow_comes_down_where_it_was_aimed() =>
        Gen.Select(Gen.Double[3, 40], Gen.Double[-12, 12], Gen.Double[14, 34]).Sample((dx, dy, speed) =>
        {
            var (x, y, up, time) = (0.0, 0.0, Missiles.Aim(dx, dy, speed), 0.0);
            // The same steps as are taken with it in the air.
            while (x < dx)
            {
                up += 20 * Tick;
                (x, y, time) = (x + speed * Tick, y + up * Tick, time + Tick);
            }
            Assert.Equal(dy, y, 1.0 + 0.02 * Math.Abs(up));
        });
}
