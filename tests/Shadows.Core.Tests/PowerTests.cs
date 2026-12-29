using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

public class PowerTests
{
    private static readonly Item Coal = Tile.Coal;

    /// <summary>A row of lamps on a wire along the floor, from one square to another, with a button before the first of them.</summary>
    private static void Lamps(Room room, int from, int to, int up = 0)
    {
        for (var across = from - 1; across <= to; across++)
        {
            if (across >= from) room.Lands.Change(Any.Middle, room.At(across, up).X, room.At(across, up).Row, Tile.Lamp);
            room.Wire(across, up);
        }
        room.Fit(Part.Button, from - 1, up, wire: true);
    }

    private static int Lit(Room room, int from, int to, int up = 0) => Enumerable.Range(from, to - from + 1).Count(across => room.Journey.IsLit(room.At(across, up)));

    private static List<Notice> Hear(Room room)
    {
        var told = new List<Notice>();
        room.Realm.Told += (_, notice) => told.Add(notice);
        return told;
    }

    [Fact]
    public void Lamps_on_a_wire_shine_as_far_as_the_power_goes()
    {
        var room = new Room();
        Lamps(room, 3, 17);
        var told = Hear(room);
        Press();
        Assert.Equal((0, new Notice(NoticeKind.NoPower, A: 0)), (Lit(room, 3, 17), told.Last()));
        // Any lamp with no wire looks after itself.
        room.Lands.Change(Any.Middle, room.At(20, 3).X, room.At(20, 3).Row, Tile.Lamp);
        Assert.True(room.Journey.IsLit(room.At(20, 3)));

        var burner = room.Power(18, 0, coal: 0);
        Press();
        Press();
        Assert.Equal((0, new Notice(NoticeKind.NoPower, A: 1)), (Lit(room, 3, 17), told.Last()));
        burner.Add(Coal, 5);
        room.Run(0.6);
        Assert.Equal((12, (12, 15)), (Lit(room, 3, 17), room.Journey.PowerAt(room.At(18, 0))!.Value));
        told.Clear();
        Press();
        Assert.Equal((0, 0), (Lit(room, 3, 17), told.Count));
        Press();
        Assert.Equal((12, new Notice(NoticeKind.NoPower, A: 2, B: 12)), (Lit(room, 3, 17), told.Single()));
        // One more burner is enough for all of them, wherever on the wire it is, and then a third has nothing to do.
        room.Power(2, 1);
        room.Power(10, 1);
        room.Run(0.6);
        Assert.Equal(2, new[] { (2, 1), (10, 1), (18, 0) }.Count(b => room.Journey.FittingAt(room.At(b.Item1, b.Item2)).IsOn));
        Assert.Equal((15, (24, 15)), (Lit(room, 3, 17), room.Journey.PowerAt(room.At(5, 0))!.Value));

        void Press() => room.Realm.Work(room.Ash, room.At(2, 0));
    }

    [Fact]
    public void A_burner_burns_only_while_there_is_a_use_for_it_and_somebody_there()
    {
        var room = new Room();
        Lamps(room, 3, 6);
        var burner = room.Power(7, 0, coal: 3);
        room.Run(5);
        Assert.Equal((3, false), (burner.Holds[Coal], IsRunning(7, 0)));
        room.Realm.Work(room.Ash, room.At(2, 0));
        // It is alight at once.
        Assert.Equal((2, true, 4), (burner.Holds[Coal], IsRunning(7, 0), Lit(room, 3, 6)));
        room.Run(Upkeep.CoalTime - 2);
        Assert.Equal(2, burner.Holds[Coal]);
        room.Run(4);
        Assert.Equal(1, burner.Holds[Coal]);
        // What is left of a coal is there the next time.
        room.Realm.Work(room.Ash, room.At(2, 0));
        room.Run(30);
        room.Realm.Work(room.Ash, room.At(2, 0));
        room.Run(30);
        Assert.Equal(1, burner.Holds[Coal]);
        room.Realm.Leave(room.Ash);
        for (var n = 0; n < 60 * 300; n++) room.Realm.Step();
        Assert.Equal(1, burner.Holds[Coal]);
        // With water turning a wheel, there is nothing for it to do.
        room.Ash.Journey.Pack.Add(Coal);
        Assert.Equal(Entry.Welcome, room.Realm.Join("key of ash", "ash", out var ash));
        room.Lands.Change(Any.Middle, room.At(5, 2).X, room.At(5, 2).Row, Tile.Water);
        room.Fit(Part.WaterWheel, 5, 1);
        for (var n = 0; n < 60; n++) room.Realm.Step();
        Assert.Equal((false, true, true), (IsRunning(7, 0), IsRunning(5, 1), ash!.Journey.IsLit(room.At(3, 0))));

        bool IsRunning(int across, int up) => room.Lands.At(Any.Middle, room.At(across, up).X).FittingAt(room.At(across, up).Row).IsOn;
    }

    [Fact]
    public void One_generator_feeds_every_wire_that_touches_it_and_leaves_each_its_own_button()
    {
        var room = new Room();
        Lamps(room, 3, 6, up: 2);
        room.Power(7, 2);
        // Another wire on the far side of it, which would go the same way as the first if they were one.
        for (var across = 8; across < 12; across++) room.Wire(across, 2);
        room.Fit(Part.Button, 12, 2, wire: true);
        room.Lands.Change(Any.Middle, room.At(10, 2).X, room.At(10, 2).Row, Tile.Lamp);
        // And one with nothing to switch it, under it.
        room.Wire(7, 1);
        room.Lands.Change(Any.Middle, room.At(7, 1).X, room.At(7, 1).Row, Tile.Lamp);
        room.Run(0.6);
        Assert.Equal((0, false, true), (Lit(room, 3, 6, up: 2), room.Journey.IsLit(room.At(10, 2)), room.Journey.IsLit(room.At(7, 1))));
        room.Realm.Work(room.Ash, room.At(2, 2));
        Assert.Equal((4, false), (Lit(room, 3, 6, up: 2), room.Journey.IsLit(room.At(10, 2))));
        room.Realm.Work(room.Ash, room.At(2, 2));
        room.Stand(room.Ash, 10);
        room.Realm.Work(room.Ash, room.At(12, 2));
        Assert.Equal((0, true), (Lit(room, 3, 6, up: 2), room.Journey.IsLit(room.At(10, 2))));
    }

    /// <summary>However wires and generators are laid out, each lot of wires that hang together has as many lamps lit as there is power for, and it makes no odds what was put up first.</summary>
    [Fact]
    public void Everyone_who_knows_what_is_on_the_walls_agrees_which_lamps_are_lit()
    {
        const int size = 7;
        var most = 0;
        Gen.Select(Gen.Int[0, 11].Array[size * size], Gen.Int[0, 1000]).Sample((squares, seed) =>
        {
            var plan = squares.Select((what, n) => (X: n % size, Row: 300 + n / size, What: what)).ToArray();
            var (edits, again) = (Lay(plan), Lay([.. plan.OrderBy(p => (p.X * 7919 + p.Row * 104729 + seed) % 1009)]));
            var layout = new Layout(edits, Any.Middle);
            bool IsLamp((int X, int Row, int What) p) => p.What is 4 or 5;
            bool IsWired((int X, int Row, int What) p) => p.What is >= 1 and <= 7;
            // Gathered another way: everything starts by itself, and joins whatever it touches until nothing changes.
            var circuit = plan.ToDictionary(p => (p.X, p.Row), p => p.Row * size + p.X);
            Settle(circuit, (a, b) => IsWired(a) && IsWired(b));
            var mains = new Dictionary<(int, int), int>(circuit);
            Settle(mains, (a, b) => (IsWired(a) && IsWired(b)) || (a.What is 6 or 8 or 9 && IsWired(b)) || (b.What is 6 or 8 or 9 && IsWired(a)));
            foreach (var group in plan.Where(IsWired).GroupBy(p => mains[(p.X, p.Row)]))
            {
                var made = plan.Where(p => mains[(p.X, p.Row)] == group.Key).Sum(p => p.What switch { 6 or 8 => Part.WaterWheel.Power(), _ => 0 });
                var on = group.Where(p => IsLamp(p) && plan.Where(b => b.What is 2 or 3 && circuit[(b.X, b.Row)] == circuit[(p.X, p.Row)]).ToArray() is var buttons && (buttons.Length == 0 || buttons.Count(b => b.What == 3) % 2 == 1)).ToArray();
                var lit = group.Where(p => IsLamp(p) && layout.IsLit(new Spot(p.X, p.Row))).ToArray();
                Assert.Equal(Math.Min(made, on.Length), lit.Length);
                Assert.Empty(lit.Except(on));
                most = Math.Max(most, lit.Length);
            }
            var other = new Layout(again, Any.Middle);
            Assert.All(plan.Where(IsLamp), p => Assert.Equal(layout.IsLit(new Spot(p.X, p.Row)), other.IsLit(new Spot(p.X, p.Row))));

            void Settle(Dictionary<(int, int), int> of, Func<(int X, int Row, int What), (int X, int Row, int What), bool> joins)
            {
                for (var hasChanged = true; hasChanged;)
                {
                    hasChanged = false;
                    foreach (var a in plan)
                        foreach (var b in plan)
                            if (Math.Abs(a.X - b.X) + Math.Abs(a.Row - b.Row) == 1 && joins(a, b) && of[(a.X, a.Row)] < of[(b.X, b.Row)]) (of[(b.X, b.Row)], hasChanged) = (of[(a.X, a.Row)], true);
                }
            }
        }, iter: 300, threads: 1);
        Assert.True(most > 4);

        // Bare wire, buttons out and in, lamps, a generator on a wire and off one that runs, and one that doesn't.
        static EditBook Lay((int X, int Row, int What)[] plan)
        {
            var edits = new EditBook();
            foreach (var (x, row, what) in plan)
            {
                if (what is 4 or 5) edits.Record(Any.Middle, x, row, Tile.Lamp);
                edits.Fit(Any.Middle, x, row, default(Fitting).With(what switch { 2 or 3 => Part.Button, 6 or 8 or 9 => Part.WaterWheel, _ => Part.None }).Wire(what is >= 1 and <= 7).Switch(what is 3 or 6 or 8));
            }
            return edits;
        }
    }

    [Fact]
    public void Wind_sun_and_water_each_want_their_own_kind_of_place()
    {
        var (ash, _, _, lands) = Any.NewJourney();
        var ground = lands.At(Any.Middle, 0).Surface;
        for (var row = 1; row < ground; row++) lands.Change(Any.Middle, 0, row, Tile.Air);
        Assert.Equal((Idle.TooLow, Idle.TooLow, Idle.None), (Wind(1), Wind(4), Wind(5)));
        Assert.Equal((Idle.None, Idle.None), (Sun(1), Sun(30)));
        // Glass keeps the wind off and lets the sun in, and a lamp does neither.
        foreach (var (over, wind, sun) in new[] { (Tile.Glass, Idle.Covered, Idle.None), (Tile.Lamp, Idle.None, Idle.None), (Tile.Wood, Idle.Covered, Idle.Covered) })
        {
            lands.Change(Any.Middle, 0, ground - 40, over);
            Assert.Equal((wind, sun), (Wind(9), Sun(9)));
            Assert.Equal((Idle.None, Idle.None), (Wind(50), Sun(50)));
        }
        // What only passes overhead is no roof.
        foreach (var x in new[] { 0, 1 }) lands.Change(Any.Middle, x, ground - 40, Tile.Air);
        lands.Fit(Any.Middle, 0, ground - 20, Fitting.Of(Part.WallTrack, hasWall: true));
        lands.Build(MachineKind.Platform, Any.Middle, new Spot(0, ground - 20), [((0, 0), Tile.Platform)]);
        Assert.Equal((Idle.None, Idle.None), (Wind(9), Sun(9)));

        var night = Any.Middle.With(Dial.Light, Dimensions.Sun.UntilSunset + 1);
        Assert.True(Dimensions.Sun.IsUp(night.Turn(Dial.Light, -1)));
        Assert.Equal((Idle.None, Idle.TooDark), (Engines.WhyIdle(lands, night, High(night), Part.WindGenerator), Engines.WhyIdle(lands, night, High(night), Part.SolarPanel)));

        Assert.Equal(Idle.Dry, Water(9));
        foreach (var (dx, up, idle) in new[] { (0, 9, Idle.None), (0, 8, Idle.None), (1, 9, Idle.None), (0, 7, Idle.Dry), (1, 8, Idle.Dry) })
        {
            lands.Change(Any.Middle, dx, ground - up, Tile.Water);
            Assert.Equal(idle, Water(9));
            lands.Change(Any.Middle, dx, ground - up, Tile.Air);
        }

        Spot High(DimensionId id) => new(0, Math.Max(1, lands.At(id, 0).Surface - 60));
        Idle Wind(int up) => ash.WhyIdle(new Spot(0, ground - up), Part.WindGenerator);
        Idle Sun(int up) => ash.WhyIdle(new Spot(0, ground - up), Part.SolarPanel);
        Idle Water(int up) => ash.WhyIdle(new Spot(0, ground - up), Part.WaterWheel);
    }

    [Fact]
    public void An_elevator_wants_power_to_spare_and_makes_a_burner_burn_as_it_goes()
    {
        var room = new Room();
        var lift = room.Elevator();
        var burner = room.Realm.Chests.In(Any.Middle, room.At(15, 0), StoreKind.Burner);
        Assert.True(burner.TryTake(Coal, 48));
        var told = Hear(room);
        room.Stand(room.Ash, 13);
        room.Realm.Work(room.Ash, room.At(14, 0));
        Assert.True(!lift.IsSettled && IsBurning());
        room.Run(4);
        Assert.Equal((true, false, room.At(10, 12), 1, 0), (lift.IsSettled, IsBurning(), lift.Motion.At, burner.Holds[Coal], told.Count));

        // Nine lamps leave too little of twelve, and eight leave just enough.
        Lamps(room, 17, 25);
        room.Fit(Part.None, 16, 0, wire: true);
        room.Run(0.6);
        Assert.Equal((12, 9), room.Journey.PowerAt(room.At(14, 0)));
        room.Realm.Work(room.Ash, room.At(14, 0));
        Assert.Equal((true, new Notice(NoticeKind.NoPower, A: 2, B: 12)), (lift.IsSettled, Assert.Single(told)));
        room.Lands.Change(Any.Middle, room.At(25, 0).X, room.At(25, 0).Row, Tile.Air);
        room.Realm.Work(room.Ash, room.At(14, 0));
        room.Realm.Work(room.Ash, room.At(14, 0));
        Assert.False(lift.IsSettled);
        room.Run(4);

        // Nothing in the burner, and then no burner.
        burner.Empty();
        room.Fit(Part.None, 15, 0);
        room.Power(15, 0, coal: 0);
        room.Run(130);
        room.Stand(room.Ash, 14, 11);
        told.Clear();
        room.Realm.Work(room.Ash, room.At(14, 12));
        room.Fit(Part.None, 15, 0);
        room.Realm.Work(room.Ash, room.At(14, 12));
        Assert.Equal([new(NoticeKind.NoPower, A: 1), new(NoticeKind.NoPower, A: 0)], told);
        Assert.True(lift.IsSettled);

        bool IsBurning() => room.Lands.At(Any.Middle, room.At(15, 0).X).FittingAt(room.At(15, 0).Row).IsOn;
    }

    [Fact]
    public void A_cart_burns_coal_for_every_square_it_goes_and_never_sets_off_without_enough()
    {
        var room = new Room();
        for (var across = 1; across <= 27; across++) room.Fit(Part.GroundTrack, across, 0, wire: across is 1 or 27);
        room.Fit(Part.Button, 1, 1, wire: true);
        room.Fit(Part.Button, 27, 1, wire: true);
        // Somewhere to stand out of its way.
        foreach (var across in new[] { 5, 23 }) room.Lands.Change(Any.Middle, room.At(across, 3).X, room.At(across, 3).Row, Tile.Brick);
        Assert.True(room.Put(Tile.Cart, 1, 0) && room.Put(Tile.Cart, 2, 0));
        var (cart, told) = (room.Only, Hear(room));
        Press(1);
        Assert.Equal((true, new Notice(NoticeKind.NoFuel, A: 1)), (cart.IsSettled, Assert.Single(told)));

        // Whichever block of it is opened, there is one store of coal, and it takes nothing else.
        room.Stand(room.Ash, 4);
        room.Journey.Pack.Add(Coal, 700);
        room.Realm.Open(room.Ash, room.At(2, 0));
        room.Realm.PutIn(room.Ash, Tile.Wood, 5);
        room.Realm.PutIn(room.Ash, Coal, 700);
        Assert.Equal((StoreKind.Cart, 500, 1), (room.Journey.Opened!.Kind, room.Journey.Opened.Holds[Coal], room.Journey.Opened.Holds.Count));
        Assert.True(room.Realm.Chests.FuelOf(cart)!.TryTake(Coal, 498));
        room.Realm.Open(room.Ash, room.At(1, 0));
        Assert.Equal(2, room.Journey.Opened.Holds[Coal]);

        // From one end to the other is twenty-five squares, so one coal is enough for four times of it and no more.
        for (var n = 0; n < 4; n++)
        {
            Press(n % 2 == 0 ? 1 : 27);
            room.Run(5);
            Assert.Equal((true, 1), (cart.IsSettled, room.Realm.Chests.FuelOf(cart)!.Holds[Coal]));
        }
        // Sent back before it is far along, it has only paid for as far as it went.
        Press(1);
        Assert.Empty(room.Realm.Chests.FuelOf(cart)!.Holds);
        room.Run(0.7);
        Press(1);
        room.Run(4);
        Assert.Equal(Track.Folded(room.At(1, 0)), cart.Motion.At);
        for (var n = 0; n < 3; n++)
        {
            Press(n % 2 == 0 ? 1 : 27);
            room.Run(5);
        }
        Assert.Single(told);
        told.Clear();
        Press(27);
        Assert.Equal((true, new Notice(NoticeKind.NoFuel, A: 1)), (cart.IsSettled, Assert.Single(told)));

        // Its coal is there again after a save, and comes away with the last of it.
        room.Fuel(cart, 7);
        Assert.Equal(7, Again(room.Realm).Chests.Filled.Single(c => c.Kind == StoreKind.Cart).Holds[Coal]);
        room.Journey.Pack.Replace(room.Journey.Pack.List.Where(h => h.Item != Tile.Wood && h.Item != Coal));
        room.Stand(room.Ash, 23);
        room.Run(3, (room.Ash, new Intent { Dig = cart.Motion.At }));
        Assert.Equal((0, 7), (room.Lands.Machines.All.Count, room.Journey.Pack[Coal] + Any.Lying(room.Realm, Coal)));

        void Press(int across)
        {
            room.Stand(room.Ash, across < 5 ? 5.5 : 23.5, 4);
            room.Realm.Work(room.Ash, room.At(across, 1));
        }
    }

    /// <summary>However a cart's way is cut up, it takes what the whole of it would: a coal for every hundred squares or part of them.</summary>
    [Fact]
    public void Coal_is_never_lost_to_rounding() =>
        Gen.Int[0, 12].Select(n => n < 9 ? n * 17 : (n - 8) * 100).Array[1, 12].Sample(ways =>
        {
            var room = new Room();
            room.Fit(Part.GroundTrack, 6, 0);
            Assert.True(room.Put(Tile.Cart, 6, 0));
            var (engines, fuel) = (new Engines(room.Lands, room.Realm.Chests), room.Fuel(room.Only));
            var gone = 0;
            foreach (var way in ways)
            {
                Assert.Null(engines.Stoke(room.Only, way));
                Assert.Equal(((gone += way) + 99) / 100, 50 - fuel.Holds[Coal]);
            }
        }, iter: 40);

    /// <summary>A windmill with four sails, high up in the open, that is wired to a grinder.</summary>
    private static (Realm Realm, Chest Grinder, Spot At, Machine Mill) Windmill(int sail = 2, int down = 0)
    {
        var realm = Any.NewRealm();
        var lands = realm.Lands;
        var hub = new Spot(0, Enumerable.Range(-6, 13).Min(x => lands.At(Any.Middle, x).Surface) - 15 + down);
        for (var row = hub.Row; row <= hub.Row + 6; row++) lands.Fit(Any.Middle, 0, row, Fitting.Of(row == hub.Row ? Part.WallSpinner : row == hub.Row + 5 ? Part.Button : row == hub.Row + 6 ? Part.Grinder : Part.None, hasWire: true, hasWall: true));
        var mill = lands.Build(MachineKind.Wheel, Any.Middle, hub, [((0, 0), Tile.Wood), .. from n in Enumerable.Range(1, sail) from off in new[] { (n, 0), (-n, 0), (0, n), (0, -n) } select (off, Tile.Wood)]);
        var at = new Spot(0, hub.Row + 6);
        return (realm, realm.Chests.In(Any.Middle, at, StoreKind.Grinder), at, mill);
    }

    private static void Turn(Realm realm, Spot grinder, bool on = true) => realm.Lands.Fit(Any.Middle, 0, grinder.Row - 1, Fitting.Of(Part.Button, hasWire: true, hasWall: true).Switch(on));

    private static void Run(Realm realm, double seconds)
    {
        for (var n = 0; n < seconds * 60; n++) realm.Step();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_windmill_grinds_what_is_in_a_grinder_and_a_bigger_one_grinds_faster(int sail)
    {
        var (realm, grinder, at, mill) = Windmill(sail);
        grinder.Add(Tile.Stone, 500);
        Assert.Equal(Idle.Still, Engines.WhyIdle(realm.Lands, Any.Middle, at, Part.Grinder));
        Run(realm, 10);
        Assert.Equal((500, false), (grinder.Holds[Tile.Stone], IsRunning()));
        Turn(realm, at);
        // Nobody has to be there for the wind to blow.
        Run(realm, 60);
        Assert.InRange(grinder.Holds[Tile.Sand], 60 * 4 * sail / Upkeep.Toil - 1, 60 * 4 * sail / Upkeep.Toil);
        Assert.Equal((500, true, Idle.None), (grinder.Holds[Tile.Stone] + grinder.Holds[Tile.Sand], IsRunning(), Engines.WhyIdle(realm.Lands, Any.Middle, at, Part.Grinder)));
        // It stops with the windmill, which is switched off when it has most of its way round still to go.
        while (mill.Motion.Progress > 0.3) realm.Step();
        Turn(realm, at, on: false);
        var ash = Any.Enter(realm, "ash");
        Run(realm, 0.6);
        // It goes on round to where it stops, but nothing is left behind it.
        Assert.Equal((false, false), (mill.IsSettled, IsRunning()));
        var ground = grinder.Holds[Tile.Sand];
        Run(realm, 20);
        Assert.Equal((true, false, ground), (mill.IsSettled, IsRunning(), grinder.Holds[Tile.Sand]));

        bool IsRunning() => realm.Lands.At(Any.Middle, 0).FittingAt(at.Row).IsOn;
    }

    [Fact]
    public void Two_grinders_share_a_windmill_and_only_one_on_its_own_wire_is_turned()
    {
        var (realm, first, at, _) = Windmill();
        // One more that the wire runs on to, and one that it doesn't.
        realm.Lands.Fit(Any.Middle, 1, at.Row, Fitting.Of(Part.Grinder, hasWire: true, hasWall: true));
        realm.Lands.Fit(Any.Middle, 3, at.Row, Fitting.Of(Part.Grinder, hasWire: true, hasWall: true));
        Chest[] all = [first, realm.Chests.In(Any.Middle, at with { X = 1 }, StoreKind.Grinder), realm.Chests.In(Any.Middle, at with { X = 3 }, StoreKind.Grinder)];
        foreach (var grinder in all) grinder.Add(Tile.Stone, 100);
        Turn(realm, at);
        Run(realm, 60);
        // Between them, the two grind as much as one would have by itself.
        Assert.Equal([9, 9, 0], all.Select(g => g.Holds.GetValueOrDefault(Tile.Sand)));
        Assert.Equal((Idle.None, Idle.Still), (Engines.WhyIdle(realm.Lands, Any.Middle, at with { X = 1 }, Part.Grinder), Engines.WhyIdle(realm.Lands, Any.Middle, at with { X = 3 }, Part.Grinder)));
    }

    [Fact]
    public void There_is_no_wind_in_a_cave_or_under_a_roof()
    {
        foreach (var (roof, over) in new[] { (Tile.Wood, true), (Tile.Lamp, false) })
        {
            var (realm, grinder, at, mill) = Windmill();
            realm.Lands.Change(Any.Middle, 0, mill.Motion.At.Row - 8, roof);
            grinder.Add(Tile.Stone, 50);
            Turn(realm, at);
            Run(realm, 20);
            Assert.Equal((false, over), (mill.IsSettled, !grinder.Holds.ContainsKey(Tile.Sand)));
        }
        var room = new Room();
        for (var up = 3; up <= 9; up++) room.Fit(up == 9 ? Part.WallSpinner : up == 3 ? Part.Button : up == 4 ? Part.Grinder : Part.None, 12, up, wire: true);
        for (var row = 1; row <= room.Floor - Room.High; row++) room.Lands.Change(Any.Middle, room.At(12, 0).X, row, Tile.Air);
        Assert.True(room.Put(Tile.Wood, 12, 9) && room.Put(Tile.Wood, 13, 9));
        room.Stand(room.Ash, 12);
        room.Realm.Work(room.Ash, room.At(12, 3));
        room.Run(1);
        Assert.False(room.Only.IsSettled);
        Assert.Equal(Idle.Still, room.Journey.WhyIdle(room.At(12, 4), Part.Grinder));
    }

    /// <summary>Whatever is put in a grinder, all of it is there or has been ground, and it goes on until no more can be.</summary>
    [Fact]
    public void Nothing_is_lost_in_a_grinder()
    {
        Item[] raw = [.. Grinding.All.Select(g => g.Raw)];
        Gen.Int[0, 450].Array[raw.Length].Sample(counts =>
        {
            var (realm, grinder, at, _) = Windmill(sail: 3);
            var put = new int[raw.Length];
            for (var n = 0; n < raw.Length; n++)
                if (Math.Min(counts[n] / (n + 1), grinder.RoomFor(raw[n])) is > 0 and var fits) grinder.Add(raw[n], put[n] = fits);
            Turn(realm, at);
            Run(realm, 90);
            foreach (var (grinding, had) in Grinding.All.Zip(put))
            {
                var (left, made) = (grinder.Holds.GetValueOrDefault(grinding.Raw), grinder.Holds.GetValueOrDefault(grinding.Makes));
                Assert.Equal(had, left + made / grinding.Count * grinding.Takes);
                Assert.Equal(0, made % grinding.Count);
            }
            Assert.InRange(grinder.PlacesUsed, 0, grinder.Places);
            Assert.Equal(grinder.List.Order(), Again(realm).Chests.Filled.SelectMany(c => c.List).Order());
        }, iter: 25);
    }

    [Fact]
    public void A_grinder_with_no_room_for_what_it_makes_waits()
    {
        var (realm, grinder, at, _) = Windmill();
        grinder.Add(Tile.Stone, 1000);
        Turn(realm, at);
        Run(realm, 30);
        Assert.Equal((1000, false), (grinder.Holds[Tile.Stone], realm.Lands.At(Any.Middle, 0).FittingAt(at.Row).IsOn));
        grinder.TryTake(Tile.Stone, 100);
        Run(realm, 30);
        Assert.True(grinder.Holds[Tile.Sand] > 5);
    }

    [Fact]
    public void Grinding_never_makes_anything_heavier_or_goes_round_in_a_circle()
    {
        Assert.Equal(Grinding.All.Length, Grinding.All.Select(g => g.Raw).Distinct().Count());
        foreach (var grinding in Grinding.All)
        {
            Assert.InRange(grinding.Makes.Weight * grinding.Count, 1, grinding.Raw.Weight * grinding.Takes);
            // Everything that could ever have some of this in it.
            var reached = new HashSet<Item> { grinding.Makes };
            while (Craft.All.Where(r => r.Needs.Any(n => reached.Contains(n.Item))).Select(r => r.Makes).Concat(Grinding.All.Where(g => reached.Contains(g.Raw)).Select(g => g.Makes)).Count(reached.Add) > 0) { }
            Assert.DoesNotContain(grinding.Raw, reached);
        }
    }

    [Fact]
    public void What_is_in_a_burner_or_a_grinder_is_saved_and_comes_away_with_it()
    {
        var room = new Room();
        room.Journey.Pack.Replace([(Coal, 30), (Tile.Stone, 40), (Tile.Sand, 5)]);
        room.Fit(Part.Burner, 7, 0);
        room.Fit(Part.Grinder, 8, 0);
        Assert.Equal((StoreKind.Burner, StoreKind.Grinder, null), (room.Journey.StoreAt(room.At(7, 0)), room.Journey.StoreAt(room.At(8, 0)), room.Journey.StoreAt(room.At(9, 0))));
        foreach (var (across, item, others) in new (int, Item, Item)[] { (7, Coal, Tile.Stone), (8, Tile.Stone, Coal) })
        {
            room.Realm.Open(room.Ash, room.At(across, 0));
            room.Realm.PutIn(room.Ash, item, 25);
            room.Realm.PutIn(room.Ash, others, 25);
            room.Realm.PutIn(room.Ash, Tile.Sand, 5);
            Assert.Equal([(item, 25)], room.Journey.Opened!.List);
        }
        var back = Again(room.Realm);
        Assert.Equal([(StoreKind.Burner, 25), (StoreKind.Grinder, 25)], back.Chests.Filled.OrderBy(c => c.X).Select(c => (c.Kind, c.Holds.Single().Value)));
        room.Stand(room.Ash, 6);
        room.Run(1, (room.Ash, new Intent { Dig = room.At(7, 0) }));
        room.Run(1, (room.Ash, new Intent { Dig = room.At(8, 0) }));
        Assert.Equal((30, 40, 5, 1, 1), (room.Journey.Pack[Coal], room.Journey.Pack[Tile.Stone], room.Journey.Pack[Tile.Sand], room.Journey.Pack[Part.Burner], room.Journey.Pack[Part.Grinder]));
        Assert.Empty(room.Realm.Chests.Filled);
        // Nothing can hold what it could never have been given, and nothing is held where there is nothing to hold it.
        Assert.Null(Chest.From(Any.Middle, 0, 300, false, [(Tile.Stone, 1)], StoreKind.Burner));
        Assert.Null(Chest.From(Any.Middle, 0, 300, false, [(Coal, 1)], StoreKind.Grinder));
        Assert.Null(Chest.From(Any.Middle, 0, 300, true, [], StoreKind.Cart));
        Assert.NotNull(Chest.From(Any.Middle, 0, 300, false, [(Tile.Sand, 1)], StoreKind.Grinder));
        foreach (var kind in new[] { StoreKind.Burner, StoreKind.Grinder, StoreKind.Cart })
        {
            var realm = Any.NewRealm();
            realm.Edits.Record(Any.Middle, 5, 250, Tile.Chest);
            realm.Chests.Restore(Chest.From(Any.Middle, 5, 250, false, [(kind == StoreKind.Grinder ? Tile.Stone : Coal, 1)], kind)!);
            Assert.Throws<InvalidDataException>(() => Again(realm));
        }
    }

    [Fact]
    public void Generators_stand_on_something_and_two_of_them_can_hang()
    {
        var room = new Room();
        Part[] all = [Part.Burner, Part.WindGenerator, Part.SolarPanel, Part.WaterWheel, Part.Grinder];
        Assert.All(all, part => Assert.True(room.Journey.CanPlace(room.At(7, 0), part)));
        Assert.Equal([Part.WindGenerator, Part.WaterWheel], all.Where(part => room.Journey.CanPlace(room.At(7, 3), part)));
        // Out in the open there is no wall for them to hang on.
        var sky = new Spot(room.West + 5, room.Lands.At(Any.Middle, room.West + 5).Surface - 8);
        room.Journey.Body.State = new BodyState(sky.X + 0.5, sky.Row, 0, 0, false, 1);
        Assert.DoesNotContain(all, part => room.Journey.CanPlace(sky, part));
        room.Lands.Change(Any.Middle, sky.X, sky.Row + 1, Tile.Wood);
        Assert.All(all, part => Assert.True(room.Journey.CanPlace(sky, part)));
    }

    [Fact]
    public void A_button_is_found_before_the_coal_that_something_runs_on()
    {
        var room = new Room();
        for (var across = 5; across <= 8; across++) room.Fit(Part.GroundTrack, across, 0);
        Assert.True(room.Put(Tile.Cart, 6, 0));
        room.Stand(room.Ash, 6.5, 1);
        Assert.Equal(room.At(6, 0), room.Journey.UsefulNear());
        room.Power(5, 1);
        room.Fit(Part.Button, 9, 3, wire: true);
        Assert.Equal(room.At(9, 3), room.Journey.UsefulNear());
        // A grinder has things put in it all the time, so it is as good as a chest.
        room.Fit(Part.Grinder, 8, 0);
        Assert.Equal(room.At(8, 0), room.Journey.UsefulNear());
    }

    private static Realm Again(Realm realm)
    {
        var kept = new MemoryStream();
        SavedRealm.Write(kept, realm);
        return SavedRealm.Read(new MemoryStream(kept.ToArray()));
    }
}
