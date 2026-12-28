using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

public class MachineTests
{
    /// <summary>
    /// A room cut out of rock, thirty squares wide and twenty high, with a builder in it who has some of everything. The
    /// west end of its floor is (<see cref="West"/>, <see cref="Floor"/>), counted from the last row that is open.
    /// </summary>
    private sealed class Room
    {
        public const int Wide = 30, High = 20;
        public readonly Realm Realm = Any.NewRealm();
        public readonly Traveller Ash;
        public readonly int West, Floor;

        public Room()
        {
            Ash = Any.Enter(Realm, "ash");
            Any.School(Ash.Journey.Character, CharacterClass.Builder, (AttributeKind.Skill, 12), (AttributeKind.Strength, 10));
            (West, Floor) = (-10, Realm.Lands.At(Any.Middle, 0).Surface + 60);
            for (var x = West - 3; x < West + Wide + 3; x++)
                for (var row = Floor - High - 2; row <= Floor + 3; row++)
                    Realm.Lands.Change(Any.Middle, x, row, x >= West && x < West + Wide && row <= Floor && row > Floor - High ? Tile.Air : Tile.Brick);
            foreach (var thing in Kit) Journey.Pack.Add(thing, thing.Weight == 1 ? 40 : 10);
            Journey.Pack.Add(Item.Cutter);
            Stand(Ash, 5);
        }

        public static readonly Item[] Kit = [Tile.Platform, Tile.Cart, Tile.Wood, Tile.Lamp, Tile.Chest, Tile.Glass, Tile.Door, Part.Wire, Part.BackWall, Part.WallTrack, Part.GroundTrack, Part.WallRotator, Part.FloorRotator, Part.WallSpinner, Part.FloorSpinner, Part.Button, Part.Detector];

        public Journey Journey => Ash.Journey;
        public Lands Lands => Realm.Lands;
        public Layout Layout => Lands.LayoutOf(Any.Middle);

        /// <summary>A square by how far it is from the west end and up from the floor.</summary>
        public Spot At(int across, int up) => new(West + across, Floor - up);

        public Traveller Enter(string name, int across, CharacterClass what = CharacterClass.Fighter)
        {
            var who = Any.Enter(Realm, name);
            Any.School(who.Journey.Character, what, (AttributeKind.Strength, 10));
            Stand(who, across);
            return who;
        }

        public void Stand(Traveller who, double across, int up = 0)
        {
            who.Journey.Curtain.Jump(Any.Middle, (int)Math.Floor(West + across));
            who.Journey.Body.State = new BodyState(West + across, Floor + 1 - up, 0, 0, true, 1);
        }

        public Tile See(int across, int up) => Lands.At(Any.Middle, West + across)[Floor - up];

        /// <summary>Puts something somewhere without anyone having to walk there first.</summary>
        public void Fit(Part part, int across, int up, bool wire = false)
        {
            var at = At(across, up);
            Lands.Fit(Any.Middle, at.X, at.Row, Lands.At(Any.Middle, at.X).FittingAt(at.Row).With(part).Wire(wire));
        }

        public void Wire(int across, int up) => Lands.Fit(Any.Middle, At(across, up).X, At(across, up).Row, Lands.At(Any.Middle, At(across, up).X).FittingAt(At(across, up).Row).Wire(true));

        /// <summary>Has the builder put something down, wherever that is, and says whether it is there now.</summary>
        public bool Put(Item item, int across, int up, bool isApart = false)
        {
            var (was, at) = ((Journey.Body.State, Journey.Curtain.State), At(across, up));
            foreach (var (x, u) in new[] { (across - 3, up), (across + 3, up), (across - 2, up + 3), (across + 2, up + 3), (across - 2, up - 3), (across, up + 4), (across, up - 5) })
            {
                Journey.Body.State = new BodyState(West + x + 0.5, Floor + 1 - u, 0, 0, false, 1);
                Journey.Step(new Intent { Holding = item }, Journey.Tick / 1000);
                if (!Journey.CanPlace(at, item, isApart)) continue;
                var before = Journey.Pack[item == Item.Cutter ? Part.Wire : item];
                Journey.Step(new Intent { Holding = item, Place = at, Down = isApart }, Journey.Tick / 1000);
                Journey.Correct(was.Item1, was.Item2);
                return Journey.Pack[item == Item.Cutter ? Part.Wire : item] == before - 1;
            }
            Journey.Correct(was.Item1, was.Item2);
            return false;
        }

        public void Run(double seconds, params ReadOnlySpan<(Traveller Who, Intent Want)> doing)
        {
            for (var n = 0; n < seconds * 60; n++)
            {
                foreach (var t in Realm.Here.ToArray())
                {
                    var want = new Intent();
                    foreach (var (who, wants) in doing) if (who == t) want = wants;
                    Realm.Act(t, want);
                }
                Realm.Step(Journey.Tick);
            }
        }

        public Machine Only => Assert.Single(Lands.Machines.All);

        /// <summary>A platform three wide on a track from the floor to twelve up, with a button at the bottom and at the top.</summary>
        public Machine Elevator()
        {
            for (var up = 0; up <= 12; up++) Fit(Part.WallTrack, 10, up, wire: up is 0 or 12);
            foreach (var up in new[] { 0, 12 })
            {
                for (var across = 11; across < 14; across++) Wire(across, up);
                Fit(Part.Button, 14, up, wire: true);
            }
            Assert.True(Put(Tile.Platform, 10, 0) && Put(Tile.Platform, 9, 0) && Put(Tile.Platform, 11, 0));
            return Only;
        }

        /// <summary>Everything there is of one kind, wherever it has got to.</summary>
        public long All(Item item)
        {
            var total = Any.Lying(Realm, item) + Realm.Here.Sum(t => (long)t.Journey.Pack[item]);
            if (item.AsTile is { } tile)
                return total + Lands.Machines.All.Sum(m => m.Pieces.Values.Count(t => t == tile)) + (from x in Enumerable.Range(West - 3, Wide + 6)
                                                                                                         from row in Enumerable.Range(Floor - High - 2, High + 6)
                                                                                                         where Realm.Edits.At(Any.Middle, x, row) is { } there && there.Yield() == tile
                                                                                                         select 1).Count();
            foreach (var (_, _, fitting) in Realm.Edits.FittingsIn(Any.Middle))
                total += item == Part.Wire ? fitting.HasWire ? 1 : 0 : item == Part.BackWall ? fitting.HasWall ? 1 : 0 : item.AsPart is { } part && fitting.Part.Yield() == part ? 1 : 0;
            return total;
        }
    }

    [Fact]
    public void A_button_sends_an_elevator_up_with_whoever_is_on_it_and_back_down()
    {
        var room = new Room();
        var lift = room.Elevator();
        room.Stand(room.Ash, 10.5, 1);
        room.Run(0.2);
        Assert.Equal(room.Floor, room.Journey.Body.Feet);
        room.Realm.Work(room.Ash, room.At(14, 0));
        var last = room.Journey.Body.Feet;
        for (var n = 0; n < 240; n++)
        {
            room.Run(Journey.Tick);
            Assert.True(room.Journey.Body.Grounded);
            Assert.InRange(last - room.Journey.Body.Feet, -1e-9, 0.2);
            last = room.Journey.Body.Feet;
        }
        Assert.Equal((room.Floor - 12, room.At(10, 12), true), (last, lift.Motion.At, lift.IsSettled));
        Assert.Equal((Tile.Platform, Tile.Air), (room.See(9, 12), room.See(9, 0)));

        // The button beside it now sends it to the only other place there is to stop.
        room.Realm.Work(room.Ash, room.At(14, 12));
        room.Run(4);
        Assert.Equal((room.Floor, room.At(10, 0)), (room.Journey.Body.Feet, lift.Motion.At));
        // And from up there it can be called.
        room.Stand(room.Ash, 16, 11);
        room.Realm.Work(room.Ash, room.At(14, 12));
        room.Run(0.1);
        Assert.False(lift.IsSettled);
    }

    [Fact]
    public void An_elevator_waits_for_whoever_is_under_it_or_has_no_room_above()
    {
        var room = new Room();
        var lift = room.Elevator();
        room.Realm.Work(room.Ash, room.At(10, 0));
        room.Stand(room.Ash, 14, 11);
        room.Realm.Work(room.Ash, room.At(14, 12));
        room.Stand(room.Ash, 20);
        room.Run(4);
        Assert.Equal(room.At(10, 12), lift.Motion.At);
        var birch = room.Enter("birch", 10);
        room.Stand(room.Ash, 14);
        room.Realm.Work(room.Ash, room.At(14, 0));
        room.Run(4);
        // Birch is standing where it would come down, and it stops on the way without hurting them.
        Assert.False(lift.IsSettled);
        Assert.Equal((room.Floor + 1.0, birch.Journey.Character.FullHealth), (birch.Journey.Body.Feet, birch.Journey.Health));
        // Somebody's own computer, which may not know Birch is there, leaves it where the host said it was held up.
        var held = lift.Motion;
        new Machinery(room.Lands, room.Realm.Claims).Step([], Journey.Tick, isGuess: true);
        Assert.Equal(held, lift.Motion);
        room.Stand(birch, 20);
        room.Run(2);
        Assert.Equal((room.At(10, 0), true), (lift.Motion.At, lift.IsSettled));

        // With a ceiling put in over whoever rides, it goes as high as they fit and no higher.
        for (var across = 8; across < 13; across++) if (across != 10) room.Lands.Change(Any.Middle, room.At(across, 9).X, room.At(across, 9).Row, Tile.Brick);
        room.Stand(room.Ash, 10.5, 1);
        room.Realm.Work(room.Ash, room.At(14, 0));
        room.Run(4);
        Assert.InRange(room.Floor + 1 - room.Journey.Body.Feet, 5, 9 - room.Journey.Body.Build.Height + 1e-6);
    }

    [Fact]
    public void A_cart_goes_up_and_down_with_the_ground_and_carries_what_is_built_on_it()
    {
        var room = new Room();
        int Up(int across) => across is >= 9 and < 14 ? across is 9 or 13 ? 1 : 2 : 0;
        for (var across = 3; across < 24; across++)
        {
            for (var up = 0; up < Up(across); up++) room.Lands.Change(Any.Middle, room.At(across, up).X, room.At(across, up).Row, Tile.Brick);
            Assert.True(room.Put(Part.GroundTrack, across, Up(across)), $"at {across}");
        }
        Assert.False(room.Put(Part.GroundTrack, 24, 1));
        room.Wire(23, 0);
        room.Wire(24, 0);
        room.Fit(Part.Button, 25, 0, wire: true);
        for (var across = 3; across < 7; across++) Assert.True(room.Put(Tile.Cart, across, 0));
        Assert.True(room.Put(Tile.Wood, 3, 1) && room.Put(Tile.Chest, 6, 1));
        var cart = room.Only;
        Assert.Equal(6, cart.Pieces.Count);
        // What is in the chest goes with it.
        room.Stand(room.Ash, 5, 1);
        room.Realm.Open(room.Ash, room.At(6, 1));
        room.Realm.PutIn(room.Ash, Tile.Lamp, 40);
        room.Realm.Open(room.Ash, null);

        var birch = room.Enter("birch", 26);
        room.Realm.Work(birch, room.At(25, 0));
        var highest = 0.0;
        for (var n = 0; n < 300; n++)
        {
            room.Run(Journey.Tick);
            highest = Math.Max(highest, room.Floor + 1 - room.Journey.Body.Feet);
        }
        Assert.Equal(3, highest);
        // It stops with its front where the wire is, or as near as leaves track under all of it.
        Assert.Equal((Tile.Cart, Tile.Cart, Tile.Chest, Tile.Wood, Tile.Air), (room.See(20, 0), room.See(23, 0), room.See(23, 1), room.See(20, 1), room.See(19, 0)));
        Assert.Equal(room.West + 22, room.Journey.Body.X, 3);
        room.Realm.Open(room.Ash, room.At(23, 1));
        Assert.Equal(40, room.Journey.Opened!.Holds[Tile.Lamp]);
    }

    [Fact]
    public void A_drawbridge_goes_up_and_comes_down_where_it_was()
    {
        var room = new Room();
        room.Fit(Part.WallRotator, 10, 4, wire: true);
        room.Wire(9, 4);
        room.Fit(Part.Button, 8, 4, wire: true);
        for (var across = 10; across < 16; across++) Assert.True(room.Put(Tile.Wood, across, 4));
        Assert.Equal((MachineKind.Bridge, 6), (room.Only.Kind, room.Only.Pieces.Count));
        var birch = room.Enter("birch", 15);
        room.Stand(birch, 15, 5);
        room.Run(0.5);
        Assert.Equal(room.Floor - 4, birch.Journey.Body.Feet);
        room.Realm.Work(room.Ash, room.At(8, 4));
        room.Run(2);
        for (var n = 0; n < 6; n++) Assert.Equal((Tile.Wood, n == 0 ? Tile.Wood : Tile.Air), (room.See(10, 4 + n), room.See(10 + n, 4)));
        Assert.Equal(room.Floor + 1, birch.Journey.Body.Feet);
        // Whatever is meant to stand apart from it does, even right beside it.
        room.Lands.Change(Any.Middle, room.At(8, 9).X, room.At(8, 9).Row, Tile.Stone);
        Assert.True(room.Put(Tile.Glass, 9, 9, isApart: true));
        Assert.Equal((6, Tile.Glass), (room.Only.Pieces.Count, room.See(9, 9)));
        // More can be put on while it is up, and nothing in the way of its coming down.
        Assert.False(room.Put(Tile.Brick, 13, 4) || room.Put(Tile.Glass, 13, 4));
        Assert.True(room.Put(Tile.Glass, 10, 10));
        room.Realm.Work(room.Ash, room.At(8, 4));
        room.Run(2);
        Assert.Equal((Tile.Glass, Tile.Wood, Tile.Air), (room.See(16, 4), room.See(15, 4), room.See(10, 5)));
    }

    [Fact]
    public void A_drawbridge_goes_down_if_there_is_no_room_above_and_stays_if_there_is_none_below_either()
    {
        var room = new Room();
        room.Fit(Part.WallRotator, 10, 4, wire: true);
        room.Fit(Part.Button, 9, 4, wire: true);
        for (var across = 10; across < 14; across++) Assert.True(room.Put(Tile.Wood, across, 4));
        Fill(10, 6, Tile.Stone);
        Fill(10, 2, Tile.Stone);
        room.Realm.Work(room.Ash, room.At(9, 4));
        room.Run(2);
        Assert.Equal((true, Tile.Wood, Tile.Air), (room.Only.IsSettled, room.See(13, 4), room.See(10, 3)));
        // It goes as soon as it can.
        Fill(10, 2, Tile.Air);
        room.Run(2);
        Assert.Equal((true, Tile.Air, Tile.Wood, Tile.Stone), (room.Only.IsSettled, room.See(13, 4), room.See(10, 1), room.See(10, 6)));
        // Turned about on its way back, it goes on from where it is, though there is room above by now.
        Fill(10, 6, Tile.Air);
        room.Realm.Work(room.Ash, room.At(9, 4));
        room.Run(0.5);
        room.Realm.Work(room.Ash, room.At(9, 4));
        room.Run(2);
        Assert.Equal((true, Tile.Wood, Tile.Air), (room.Only.IsSettled, room.See(10, 1), room.See(10, 6)));

        void Fill(int across, int up, Tile with) => room.Lands.Change(Any.Middle, room.At(across, up).X, room.At(across, up).Row, with);
    }

    [Fact]
    public void A_gate_opens_for_friends_and_shuts_when_they_are_clear()
    {
        var room = new Room();
        room.Realm.Claims.Place("ash", Any.Middle, room.West + 28, room.Floor);
        room.Fit(Part.FloorRotator, 15, 0, wire: true);
        for (var across = 11; across < 15; across++) room.Wire(across, 0);
        room.Fit(Part.FriendDetector, 10, 0, wire: true);
        for (var up = 1; up < 5; up++) Assert.True(room.Put(Tile.Brick, 15, up) || room.Put(Tile.Wood, 15, up));
        var gate = room.Only;
        Assert.Equal((MachineKind.Gate, true, 4), (gate.Kind, gate.IsUpright, gate.Pieces.Count));
        room.Stand(room.Ash, 2);
        var birch = room.Enter("birch", 12);
        room.Run(1);
        Assert.Equal((false, Tile.Wood), (gate.Motion.IsTurned, room.See(15, 2)));
        room.Stand(room.Ash, 11);
        room.Run(1);
        Assert.Equal((true, true, Tile.Air), (gate.Motion.IsTurned, gate.IsSettled, room.See(15, 2)));
        // It is in nobody's way while it is open, but nobody can wall it in.
        Assert.False(room.Put(Tile.Glass, 15, 2));
        room.Stand(birch, 15.5);
        room.Stand(room.Ash, 2);
        room.Run(2);
        Assert.Equal((false, false, Tile.Air), (gate.Motion.IsTurned, gate.IsSettled, room.See(15, 2)));
        room.Stand(birch, 22);
        room.Run(0.2);
        Assert.Equal((true, Tile.Wood), (gate.IsSettled, room.See(15, 2)));
        // Take the rotator away and all of it comes too.
        var wood = room.Journey.Pack[Tile.Wood];
        room.Stand(room.Ash, 13);
        room.Run(3, (room.Ash, new Intent { Dig = room.At(15, 0) }));
        Assert.Empty(room.Lands.Machines.All);
        Assert.Equal((wood + 4, Part.None), (room.Journey.Pack[Tile.Wood], room.Journey.FittingAt(room.At(15, 0)).Part));
    }

    [Fact]
    public void A_windmill_goes_round_and_round_while_it_is_switched_on_and_then_comes_back_to_how_it_was_built()
    {
        var room = new Room();
        for (var up = 3; up <= 8; up++) room.Fit(up == 8 ? Part.WallSpinner : up == 3 ? Part.Button : Part.None, 12, up, wire: true);
        (int Across, int Up)[] sails = [(12, 8), (13, 8), (14, 8), (12, 9), (12, 10), (11, 8), (10, 8), (12, 7), (12, 6)];
        foreach (var (across, up) in sails) Assert.True(room.Put(Tile.Wood, across, up));
        var mill = room.Only;
        Assert.Equal((MachineKind.Wheel, 9, room.At(12, 8)), (mill.Kind, mill.Pieces.Count, mill.Motion.At));
        // Beside it there is room for something that is no part of it, until it goes round.
        Assert.True(room.Put(Tile.Glass, 13, 9, isApart: true));
        var told = new List<Notice>();
        room.Realm.Told += (_, notice) => told.Add(notice);
        room.Stand(room.Ash, 9);
        Press();
        room.Run(1);
        Assert.Equal((true, Tile.Wood, new Notice(NoticeKind.NoRoom, A: (int)MachineKind.Wheel)), (mill.IsSettled, room.See(14, 8), Assert.Single(told)));
        // It starts as soon as it can.
        room.Lands.Change(Any.Middle, room.At(13, 9).X, room.At(13, 9).Row, Tile.Air);
        room.Run(1.25);
        Assert.Equal((true, false), (mill.Motion.IsTurned, mill.IsSettled));
        Assert.Equal(0.25, mill.Motion.Progress, 0.01);
        Assert.All(sails, s => Assert.Equal(Tile.Air, room.See(s.Across, s.Up)));
        Assert.False(room.Put(Tile.Glass, 13, 9, isApart: true) || room.Put(Tile.Glass, 14, 7, isApart: true) || room.Put(Tile.Wood, 13, 8));
        // It can't be taken down until it stops, and it is still going long after.
        room.Run(1, (room.Ash, new Intent { Dig = room.At(12, 8) }));
        room.Run(30);
        Assert.Equal((Part.WallSpinner, false), (room.Journey.FittingAt(room.At(12, 8)).Part, mill.IsSettled));
        // Thirty-two seconds and a bit are six times round and nearly half of the next.
        Assert.Equal(0.45, mill.Motion.Progress, 0.01);

        // Whoever stands where it comes to rest holds it up, and isn't hurt.
        room.Stand(room.Ash, 9);
        Press();
        room.Lands.Change(Any.Middle, room.At(14, 5).X, room.At(14, 5).Row, Tile.Brick);
        var birch = room.Enter("birch", 14);
        room.Stand(birch, 14.5, 6);
        room.Run(6);
        Assert.Equal((1.0, false, false, birch.Journey.Character.FullHealth), (mill.Motion.Progress, mill.Motion.IsTurned, mill.IsSettled, birch.Journey.Health));
        room.Stand(birch, 20);
        room.Run(0.1);
        Assert.Equal(new Motion(room.At(12, 8)), mill.Motion);
        Assert.All(sails, s => Assert.Equal(Tile.Wood, room.See(s.Across, s.Up)));
        Assert.Single(told);

        void Press() => room.Realm.Work(room.Ash, room.At(12, 3));
    }

    [Fact]
    public void A_revolving_door_lets_people_by_while_it_turns_and_needs_room_on_both_sides()
    {
        var room = new Room();
        for (var up = 0; up < 6; up++) room.Fit(up == 0 ? Part.FloorSpinner : up == 5 ? Part.Detector : Part.None, 12, up, wire: true);
        for (var up = 1; up < 5; up++) Assert.True(room.Put(Tile.Wood, 12, up));
        for (var up = 1; up < 5; up++) Assert.True(room.Put(Tile.Glass, 13, up));
        var door = room.Only;
        Assert.Equal((MachineKind.Vane, true, 8), (door.Kind, door.IsUpright, door.Pieces.Count));
        room.Lands.Change(Any.Middle, room.At(11, 3).X, room.At(11, 3).Row, Tile.Brick);
        room.Stand(room.Ash, 10);
        room.Run(1);
        Assert.Equal((true, true), (room.Journey.FittingAt(room.At(12, 5)).IsOn, door.IsSettled));
        room.Lands.Change(Any.Middle, room.At(11, 3).X, room.At(11, 3).Row, Tile.Air);
        room.Run(0.5);
        Assert.False(door.IsSettled || room.Put(Tile.Brick, 11, 3) || room.Put(Tile.Glass, 13, 2));
        room.Stand(room.Ash, 10);
        room.Run(1.5, (room.Ash, new Intent { Walk = 1 }));
        Assert.True(room.Journey.Body.X > room.West + 15);
        // It goes on to where it was, and no further, once nobody is near.
        room.Stand(room.Ash, 25);
        room.Run(3.1);
        Assert.Equal((new Motion(room.At(12, 0)), Tile.Glass), (door.Motion, room.See(13, 2)));
    }

    [Fact]
    public void A_wheel_goes_only_so_far_out_and_nothing_that_spins_is_ever_at_rest_and_switched_on()
    {
        var room = new Room();
        room.Fit(Part.WallSpinner, 15, 10);
        room.Journey.Pack.Add(Tile.Wood, 10);
        for (var n = 0; n <= Machine.WheelReach; n++) Assert.True(room.Put(Tile.Wood, 15 + n, 10));
        room.Put(Tile.Wood, 16 + Machine.WheelReach, 10);
        Assert.Equal(Machine.WheelReach + 1, room.Only.Pieces.Count);
        Assert.NotNull(Of(new Motion(room.At(15, 10)), 10));
        Assert.Null(Of(new Motion(room.At(15, 10)), 11));
        Assert.Null(Of(new Motion(room.At(15, 10)) { IsTurned = true, Progress = 1 }, 10));
        Assert.NotNull(Of(new Motion(room.At(15, 10)) { IsTurned = true, Progress = 1, IsSettled = false }, 10));

        static Machine? Of(Motion motion, int reach) => Machine.From(1, MachineKind.Wheel, Any.Middle, false, motion, [.. Enumerable.Range(0, reach + 1).Select(n => ((0, -n), Tile.Wood))]);
    }

    /// <summary>What it says it needs is all that it goes through, give or take what its corners only brush.</summary>
    [Fact]
    public void All_that_a_wheel_ever_goes_through_is_kept_clear_for_it() =>
        Gen.Select(Gen.Int[-3, 3], Gen.Int[-3, 3]).Array[1, 12].Sample(walk =>
        {
            var pieces = new HashSet<(int Dx, int Dy)> { (0, 0) };
            foreach (var (dx, dy) in walk) if (pieces.Any(p => Math.Abs(p.Dx - dx) + Math.Abs(p.Dy - dy) == 1)) pieces.Add((dx, dy));
            var wheel = Machine.From(1, MachineKind.Wheel, Any.Middle, false, new Motion(new Spot(0, 300)), [.. pieces.Select(p => (p, Tile.Wood))])!;
            var sweep = wheel.Sweep().ToHashSet();
            for (var angle = 0.0; angle < Math.Tau; angle += 0.02)
                foreach (var (dx, dy) in pieces)
                    foreach (var (u, v) in new[] { (0.0, 0.0), (0.38, 0.0), (0, 0.38), (-0.38, 0), (0, -0.38) })
                    {
                        var (x, y) = (dx + u, dy + v);
                        var at = ((int)Math.Round(x * Math.Cos(angle) - y * Math.Sin(angle)), (int)Math.Round(x * Math.Sin(angle) + y * Math.Cos(angle)));
                        Assert.Contains(at, sweep);
                    }
            // A quarter round, it is on squares that it has kept, and none are kept further off than it goes.
            Assert.All(pieces, p => Assert.Contains((-p.Dy, p.Dx), sweep));
            var far = pieces.Max(p => Math.Sqrt(p.Dx * p.Dx + p.Dy * p.Dy));
            Assert.All(sweep, s => Assert.True(Math.Sqrt(s.Dx * s.Dx + s.Dy * s.Dy) < far + 1.2));
        }, iter: 200);

    [Fact]
    public void Two_buttons_on_one_wire_work_a_lamp_like_the_switches_on_a_stair()
    {
        var room = new Room();
        room.Lands.Change(Any.Middle, room.At(6, 0).X, room.At(6, 0).Row, Tile.Lamp);
        Assert.True(room.Journey.IsLit(room.At(6, 0)));
        for (var across = 4; across < 9; across++) room.Wire(across, 0);
        room.Fit(Part.Button, 4, 0, wire: true);
        room.Fit(Part.Button, 8, 0, wire: true);
        var lit = false;
        foreach (var which in new[] { 4, 8, 8, 4, 4 })
        {
            Assert.Equal(lit, room.Journey.IsLit(room.At(6, 0)));
            room.Realm.Work(room.Ash, room.At(which, 0));
            lit = !lit;
        }
        Assert.True(room.Journey.IsLit(room.At(6, 0)));
    }

    [Fact]
    public void A_button_turns_round_what_a_detector_on_the_same_wire_does()
    {
        var room = new Room();
        room.Lands.Change(Any.Middle, room.At(6, 0).X, room.At(6, 0).Row, Tile.Lamp);
        for (var across = 4; across < 9; across++) room.Wire(across, 0);
        room.Fit(Part.Button, 4, 0, wire: true);
        room.Fit(Part.Detector, 8, 0, wire: true);
        Assert.Equal((false, true), (LitWith(25), LitWith(8)));
        room.Realm.Work(room.Ash, room.At(4, 0));
        Assert.Equal((true, false), (LitWith(25), LitWith(8)));

        bool LitWith(double across)
        {
            room.Stand(room.Ash, across);
            room.Run(Journey.Tick);
            return room.Journey.IsLit(room.At(6, 0));
        }
    }

    [Fact]
    public void Each_kind_of_detector_notices_only_what_it_looks_for()
    {
        var room = new Room();
        room.Realm.Claims.Place("ash", Any.Middle, room.West + 28, room.Floor);
        Part[] kinds = [Part.Detector, Part.FriendDetector, Part.StrangerDetector, Part.BeastDetector];
        for (var n = 0; n < 4; n++) room.Fit(kinds[n], 10, n);
        var birch = room.Enter("birch", 25);
        room.Stand(room.Ash, 25);
        Assert.Equal([false, false, false, false], Seen());
        room.Stand(room.Ash, 9);
        Assert.Equal([true, true, false, false], Seen());
        room.Stand(birch, 11);
        Assert.Equal([true, true, true, false], Seen());
        room.Stand(room.Ash, 25);
        Assert.Equal([true, false, true, false], Seen());
        room.Stand(birch, 25);
        room.Realm.Loose(BeastKind.Tusker, Any.Middle, room.West + 10, room.Floor + 1);
        Assert.Equal([false, false, false, true], Seen());

        bool[] Seen()
        {
            room.Run(Journey.Tick);
            return [.. Enumerable.Range(0, 4).Select(n => room.Journey.FittingAt(room.At(10, n)).IsOn)];
        }
    }

    [Fact]
    public void Only_a_builder_can_put_up_what_works_or_hold_a_wire_cutter_but_anyone_can_press_a_button()
    {
        var room = new Room();
        var birch = room.Enter("birch", 6, CharacterClass.Smith);
        foreach (var thing in Room.Kit) birch.Journey.Pack.Add(thing, 5);
        birch.Journey.Pack.Add(Item.Cutter);
        room.Fit(Part.Button, 5, 1);
        room.Run(Journey.Tick, (birch, new Intent { Holding = Item.Cutter }), (room.Ash, new Intent { Holding = Item.Cutter }));
        Assert.Equal((default, Item.Cutter), (birch.Journey.Held, room.Journey.Held));
        var at = room.At(8, 1);
        Assert.False(birch.Journey.CanPlace(at, Item.Cutter));
        Assert.True(room.Journey.CanPlace(at, Item.Cutter));
        Assert.All(new[] { Part.WallTrack, Part.WallRotator, Part.Button, Part.Detector }, part => Assert.True(!birch.Journey.CanPlace(at, part) && room.Journey.CanPlace(at, part)));
        Assert.All(new[] { Part.GroundTrack, Part.FloorRotator }, part => Assert.True(!birch.Journey.CanPlace(room.At(8, 0), part) && room.Journey.CanPlace(room.At(8, 0), part)));
        Assert.True(birch.Journey.CanWork(room.At(5, 1)));
        // Whatever they put on a platform is only standing beside it.
        room.Fit(Part.WallTrack, 8, 1);
        Assert.False(birch.Journey.CanPlace(room.At(8, 1), Tile.Platform));
        Assert.True(room.Journey.CanPlace(room.At(8, 1), Tile.Platform));
        Assert.All(Craft.At(Station.BuilderBench).Where(r => r.Makes.AsPart is { } part && part != Part.BackWall || r.Makes.AsTile is Tile.Platform or Tile.Cart), r => Assert.Equal(CharacterClass.Builder, r.Master));
    }

    [Fact]
    public void Wire_goes_where_there_is_a_wall_to_hold_it_and_comes_away_only_with_a_cutter()
    {
        var room = new Room();
        var sky = new Spot(room.West + 5, room.Realm.Lands.At(Any.Middle, room.West + 5).Surface - 8);
        room.Journey.Body.State = new BodyState(sky.X + 0.5, sky.Row + 6, 0, 0, false, 1);
        room.Run(Journey.Tick, (room.Ash, new Intent { Holding = Item.Cutter }));
        var open = new Spot(sky.X, sky.Row + 2);
        Item[] hung = [Item.Cutter, Part.Button, Part.Detector, Part.WallTrack, Part.WallRotator];
        Assert.DoesNotContain(hung, i => room.Journey.CanPlace(open, i));
        room.Lands.Fit(Any.Middle, open.X, open.Row, default(Fitting).Wall(true));
        Assert.All(hung, i => Assert.True(room.Journey.CanPlace(open, i)));
        room.Stand(room.Ash, 5);
        Assert.True(room.Put(Item.Cutter, 7, 1));
        // Bare hands find nothing there to take, and the cutter takes that and nothing else.
        room.Fit(Part.Button, 7, 1, wire: true);
        var wire = room.Journey.Pack[Part.Wire];
        room.Run(2, (room.Ash, new Intent { Holding = Item.Cutter, Dig = room.At(7, 1) }));
        Assert.Equal((wire + 1, Part.Button, false), (room.Journey.Pack[Part.Wire], room.Journey.FittingAt(room.At(7, 1)).Part, room.Journey.FittingAt(room.At(7, 1)).HasWire));
        room.Wire(7, 1);
        room.Run(2, (room.Ash, new Intent { Dig = room.At(7, 1) }));
        Assert.Equal((Part.None, true), (room.Journey.FittingAt(room.At(7, 1)).Part, room.Journey.FittingAt(room.At(7, 1)).HasWire));
    }

    [Fact]
    public void Grass_leaves_fiber_the_first_time_it_is_dug_up_and_never_again()
    {
        var (ash, _, _, lands) = Any.NewJourney();
        Any.School(ash.Character, CharacterClass.Builder);
        var at = Enumerable.Range(-5, 11).Select(x => new Spot(x, lands.At(Any.Middle, x).Surface)).First(s => ash.TileAt(s.X, s.Row) == Tile.Turf && ash.CanDig(s));
        for (var n = 0; n < 60 && !ash.TileAt(at.X, at.Row).IsOpen(); n++) ash.Step(new Intent { Dig = at }, Journey.Tick);
        Assert.Equal((1, 1), (ash.Pack[Good.Fiber], ash.Pack[Tile.Dirt]));
        ash.Step(new Intent { Place = at, Holding = Tile.Dirt }, Journey.Tick);
        for (var n = 0; n < 60 && !ash.TileAt(at.X, at.Row).IsOpen(); n++) ash.Step(new Intent { Dig = at }, Journey.Tick);
        Assert.Equal((1, 1), (ash.Pack[Good.Fiber], ash.Pack[Tile.Dirt]));
    }

    [Fact]
    public void Nothing_that_moves_goes_onto_land_that_belongs_to_somebody_else()
    {
        var room = new Room();
        for (var across = 1; across < 25; across++) room.Fit(Part.GroundTrack, across, 0, wire: across == 20);
        room.Fit(Part.Button, 20, 1, wire: true);
        Assert.True(room.Put(Tile.Cart, 2, 0) && room.Put(Tile.Cart, 3, 0));
        var birch = room.Enter("birch", 22);
        Assert.Equal(ClaimOutcome.Granted, room.Realm.Claims.Place("birch", Any.Middle, room.West + 12 + ClaimBook.FirstReach, room.Floor));
        var land = room.Realm.Claims.StrongholdOf("birch")!;
        room.Realm.Work(birch, room.At(20, 1));
        room.Run(4);
        Assert.Equal((land.First - 2, true), (room.Only.Motion.At.X, room.Only.IsSettled));
    }

    [Fact]
    public void A_whole_machine_can_be_set_down_at_once_but_only_where_it_would_hang_together()
    {
        var room = new Room();
        for (var up = 0; up <= 6; up++) room.Fit(Part.WallTrack, 10, up, wire: up is 0 or 6);
        room.Fit(Part.Button, 11, 6, wire: true);
        (int, int, Tile)[] deck = [(-1, 0, Tile.Platform), (0, 0, Tile.Platform), (-1, -1, Tile.Lamp)];
        Machine Build(int across, int up, params (int Dx, int Dy, Tile Tile)[] pieces) =>
            room.Lands.Build(MachineKind.Platform, Any.Middle, room.At(across, up), [.. pieces.Select(p => ((p.Dx, p.Dy), p.Tile))]);

        // Off the track, with a hole in it, and through the floor.
        Assert.Throws<ArgumentException>(() => Build(12, 0, deck));
        Assert.Throws<ArgumentException>(() => Build(10, 0, (0, 0, Tile.Platform), (2, 0, Tile.Platform)));
        Assert.Throws<ArgumentException>(() => Build(10, 0, [.. deck, (0, 1, Tile.Wood)]));
        Assert.Empty(room.Lands.Machines.All);

        var lift = Build(10, 0, deck);
        Assert.Throws<ArgumentException>(() => Build(10, 0, deck));
        Assert.Equal((Tile.Platform, Tile.Lamp), (room.See(9, 0), room.See(9, 1)));
        room.Stand(room.Ash, 14, 4);
        room.Realm.Work(room.Ash, room.At(11, 6));
        room.Run(3);
        Assert.Equal((room.At(10, 6), Tile.Lamp), (lift.Motion.At, room.See(9, 7)));
    }

    [Fact]
    public void Someone_new_can_be_a_builder_from_the_start_if_the_realm_is_for_builders()
    {
        var realm = new Realm { Arrivals = (Any.Middle, 0), Calling = CharacterClass.Builder };
        Assert.True(Any.Enter(realm, "ash").Journey.Character.IsBuilder);
    }

    [Fact]
    public void Track_never_forks_and_never_meets_itself()
    {
        var longest = new Dictionary<bool, int>();
        Gen.Select(Gen.Bool, Gen.Select(Gen.Int[0, 5], Gen.Int[0, 5]).Array[30]).Sample((ground, spots) =>
        {
            var (kind, laid) = (ground ? Part.GroundTrack : Part.WallTrack, new HashSet<Spot>());
            Part At(int x, int row) => laid.Contains(new Spot(x, row)) ? kind : Part.None;
            foreach (var (x, row) in spots)
            {
                if (laid.Contains(new Spot(x, row)) || !Track.CanGoOn(At, new Spot(x, row), kind)) continue;
                laid.Add(new Spot(x, row));
                foreach (var spot in laid)
                {
                    var track = Track.Through(At, spot)!;
                    var squares = Enumerable.Range(0, track.Length).Select(n => track[n]).ToArray();
                    longest[ground] = Math.Max(longest.GetValueOrDefault(ground), squares.Length);
                    Assert.Equal(squares.Length, squares.Distinct().Count());
                    Assert.All(squares, s => Assert.InRange(Track.Beside(kind, s).Count(n => laid.Contains(n)), 0, 2));
                    if (squares.Length > 2) Assert.DoesNotContain(squares[^1], Track.Beside(kind, squares[0]));
                    if (ground) Assert.All(squares.Zip(squares.Skip(1)), p => Assert.Equal(p.First.X + 1, p.Second.X));
                    else Assert.All(squares.Zip(squares.Skip(1)), p => Assert.Equal(1, Math.Abs(p.First.X - p.Second.X) + Math.Abs(p.First.Row - p.Second.Row)));
                    // Whichever square is asked about, it is the same track the same way round.
                    Assert.Equal(squares, Enumerable.Range(0, track.Length).Select(n => Track.Through(At, squares[0])![n]));
                }
            }
        }, iter: 200, threads: 1);
        Assert.True(longest[true] > 4 && longest[false] > 6);
    }

    /// <summary>
    /// Whatever a builder and a friend do with everything there is: nothing is made or lost, nobody is ever left inside
    /// anything, and it all comes back from a save as it was.
    /// </summary>
    [Fact]
    public void Whatever_is_built_nothing_is_lost_nobody_is_crushed_and_a_save_brings_it_back() =>
        Gen.Select(Gen.Int[0, 7], Gen.Int[0, Room.Kit.Length], Gen.Int[0, 11], Gen.Int[0, 7], Gen.Bool).Array[20, 90].Sample(acts =>
        {
            var room = new Room();
            var birch = room.Enter("birch", 9);
            // Something to begin with, or most of what is tried would have nothing to work on.
            for (var up = 0; up < 7; up++) room.Fit(Part.WallTrack, 3, up, wire: up is 1 or 6);
            for (var across = 5; across < 11; across++) room.Fit(Part.GroundTrack, across, 0, wire: across is 5 or 10);
            room.Fit(Part.Button, 4, 6, wire: true);
            room.Fit(Part.Button, 4, 1, wire: true);
            room.Fit(Part.Button, 11, 0, wire: true);
            room.Fit(Part.WallRotator, 6, 4, wire: true);
            room.Fit(Part.Detector, 5, 4, wire: true);
            room.Fit(Part.FloorRotator, 9, 7, wire: true);
            room.Fit(Part.Detector, 9, 8, wire: true);
            room.Fit(Part.WallSpinner, 1, 5, wire: true);
            foreach (var (x, u) in new[] { (1, 6), (2, 6), (0, 0), (1, 0), (2, 0), (3, 0) }) room.Wire(x, u);
            room.Fit(Part.FloorSpinner, 0, 0, wire: true);
            foreach (var (what, x, u) in new (Item, int, int)[] { (Tile.Platform, 3, 1), (Tile.Platform, 2, 1), (Tile.Wood, 2, 2), (Tile.Lamp, 2, 3), (Tile.Cart, 5, 0), (Tile.Cart, 6, 0), (Tile.Chest, 6, 1),
                (Tile.Wood, 1, 5), (Tile.Wood, 1, 6), (Tile.Glass, 0, 5), (Tile.Wood, 0, 1), (Tile.Glass, 0, 2), (Tile.Wood, 6, 4), (Tile.Glass, 7, 4), (Tile.Door, 8, 4), (Tile.Glass, 10, 7), (Tile.Wood, 11, 7) }) Assert.True(room.Put(what, x, u), $"{what} at {x}, {u}");
            Item[] kinds = [.. Room.Kit, Tile.Brick];
            var before = kinds.Select(room.All).ToArray();
            foreach (var (act, which, across, up, flag) in acts)
            {
                var (at, item) = (room.At(across, up), which < Room.Kit.Length ? Room.Kit[which] : Item.Cutter);
                switch (act)
                {
                    case < 3: room.Put(item, across, up, isApart: flag && up % 3 == 0); break;
                    case 3: room.Run(0.7, (room.Ash, new Intent { Dig = at, Holding = flag ? Item.Cutter : default })); break;
                    case 4: foreach (var (x, u) in new[] { (4, 6), (4, 1), (11, 0) }) if (which % 3 == u % 3) { room.Stand(room.Ash, Math.Min(x + 2, 11), Math.Max(0, u - 1)); room.Realm.Work(room.Ash, room.At(x, u)); } break;
                    case 5: room.Run(0.5, (birch, new Intent { Walk = flag ? 1 : -1, Jump = up > 3 })); break;
                    case 6: room.Realm.Work(room.Ash, at); break;
                    default: room.Stand(flag ? birch : room.Ash, across + 0.8, up); break;
                }
                for (var n = 0; n < 20; n++)
                {
                    room.Run(Journey.Tick, (birch, new Intent { Walk = flag ? 1 : 0 }));
                    foreach (var t in room.Realm.Here)
                    {
                        var body = t.Journey.Body;
                        Assert.True(body.Fits((x, row) => t.Journey.TileAt(x, row) is var tile && tile == Tile.Door ? Tile.Air : tile, Machinery.BoxesNear(room.Lands, Any.Middle, body.X), body.X, body.Feet), $"{t.Name} is inside something at {body.X}, {body.Feet}");
                    }
                }
                Assert.Equal(before, kinds.Select(room.All));
            }
            var filled = room.Lands.Machines.All.Where(m => m.IsShown).SelectMany(m => m.Pieces.Keys.Select(p => m.SquareOf(p, room.Layout))).ToArray();
            Assert.Equal(filled.Length, filled.Distinct().Count());

            var kept = new MemoryStream();
            SavedRealm.Write(kept, room.Realm);
            var back = SavedRealm.Read(new MemoryStream(kept.ToArray()));
            Assert.Equal(Shape(room.Realm), Shape(back));
            Assert.Equal(room.Realm.Edits.FittingsIn(Any.Middle).Order(Comparer<(int X, int Row, Fitting F)>.Create((a, b) => (a.X, a.Row).CompareTo((b.X, b.Row)))), back.Edits.FittingsIn(Any.Middle).Order(Comparer<(int X, int Row, Fitting F)>.Create((a, b) => (a.X, a.Row).CompareTo((b.X, b.Row)))));
            for (var across = 0; across < Room.Wide; across++)
                for (var up = 0; up < Room.High; up++)
                    if (room.Lands.Machines.All.All(m => m.IsSettled)) Assert.Equal(room.See(across, up), back.Lands.At(Any.Middle, room.West + across)[room.Floor - up]);

            static string[] Shape(Realm realm) => [.. realm.Lands.Machines.All.Select(m => $"{m.Kind} {m.IsUpright} {(m.RunsOnTrack ? m.Motion.Stopped : m.Motion)} {string.Join(' ', m.Pieces.OrderBy(p => p.Key).Select(p => $"{p.Key}{p.Value}"))}").Order()];
        }, iter: 60);
}
