using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

/// <summary>What becomes of the things people build once the corruption has had them, and how they come back.</summary>
public class DecayTests
{
    /// <summary>A house that somebody has built and claimed in a quiet place, with them beside their stone in the middle of it.</summary>
    private sealed class Home
    {
        public readonly Realm Realm;
        public readonly Traveller Ash;
        public readonly List<Notice> Told = [];
        public readonly DimensionId Id;
        public readonly int X, Floor;

        public Home(DimensionId? at = null, Mode mode = Mode.Normal, bool isClaimed = true)
        {
            Id = at ?? Any.Middle;
            Realm = Any.NewRealm(Id, mode: mode);
            X = House.LevelGround(Realm.Lands, Id);
            Floor = House.Build(Realm.Lands, Id, X);
            Ash = Any.Enter(Realm, "ash");
            Realm.Lands.Change(Id, X + 11, Floor - 1, Tile.ClaimStone);
            if (isClaimed) Assert.Equal(ClaimOutcome.Granted, Realm.Claims.Place("ash", Id, X + 11, Floor - 1));
            Realm.Told += (t, notice) => { if (t == Ash) Told.Add(notice); };
            Stand(Ash, off: -30);
        }

        public Lands Lands => Realm.Lands;
        public Stronghold Land => Realm.Claims.StrongholdOf("ash")!;
        public Building Built => Assert.Single(Lands.BuildingsIn(Id));
        public byte[] Packed => Realm.Edits.Pack(Id);

        public void Stand(Traveller who, int off = 0)
        {
            who.Journey.Curtain.Jump(Id, X + 9 + off);
            who.Journey.Body.State = new BodyState(X + 9.5 + off, Lands.At(Id, X + 9 + off).Surface, 0, 0, true, 1);
        }

        /// <summary>Beside the stone, whatever that is under.</summary>
        public void StandByStone() => Ash.Journey.Body.State = Ash.Journey.Body.State with { X = X + 10.5, Feet = Floor };

        public int Count(Tile tile, DimensionId? at = null) =>
            Enumerable.Range(X - 30, House.Wide + 60).Sum(x => Enumerable.Range(0, Column.Height).Count(row => Lands.At(at ?? Id, x)[row] == tile));

        /// <summary>A round goes by. The corruption gets so far, and then somebody beats its heart.</summary>
        /// <param name="isDrawnBack">It has gone all the way already, so that there is none of it to be seen.</param>
        public void Round(double reach = Blight.Most - 1, bool isDrawnBack = true)
        {
            Realm.DarknessKept = new DarknessState(new BlightState(reach, reach), 1e-9);
            Realm.Step();
            Assert.True(Realm.HurtHeart(5, "ash"));
            if (isDrawnBack) Realm.DarknessKept = new DarknessState(new BlightState(0, 0), 1);
            Told.Clear();
        }
    }

    private static readonly int Whole = House.Squares().Count(s => s.Tile == Tile.Wood);

    [Fact]
    public void Each_round_takes_whatever_was_overtaken_a_step_further_until_there_is_nothing_there()
    {
        var home = new Home(isClaimed: false);
        home.Lands.Change(home.Id, home.X + 11, home.Floor - 1, Tile.Air);
        Assert.Equal((Whole, 0, 0), (home.Count(Tile.Wood), home.Built.Decay, home.Built.Stale));

        // Once, and it is all there still. It only shows.
        var before = Rows(home);
        home.Round();
        Assert.Equal((Whole, 1, 1), (home.Count(Tile.Wood), home.Built.Decay, home.Built.Stale));
        Assert.Equal(before, Rows(home));
        Assert.All(House.Squares(), s => Assert.Equal(s.Tile == Tile.Wood, home.Lands.At(home.Id, home.X + s.C).IsWorn(home.Floor - House.Plan.Length + 1 + s.R)));

        // Twice, and it is what is seen of it two clicks away: some of the wood, in a mound with a cave in it.
        home.Round();
        Assert.Equal((2, 2), (home.Built.Decay, home.Built.Stale));
        Assert.InRange(home.Count(Tile.Wood), Whole * 0.2, Whole * 0.7);
        Assert.True(home.Lands.At(home.Id, home.X + 11).Surface < home.Floor - 6);
        Assert.Equal(0, home.Realm.Edits.CountIn(home.Id));
        home.Round();
        Assert.Equal((0, 3, 3), (home.Count(Tile.Wood), home.Built.Decay, home.Built.Stale));
        Assert.Contains(Enumerable.Range(home.Floor - 8, 8), row => home.Lands.At(home.Id, home.X + 11)[row] == Tile.Air);
        home.Round();
        Assert.Equal((0, 4, 4), (home.Count(Tile.Wood), home.Built.Decay, home.Built.Stale));
        Assert.True(home.Lands.At(home.Id, home.X + 11).Surface < home.Floor);

        // And then nobody was ever here.
        home.Round();
        Assert.Empty(home.Lands.BuildingsIn(home.Id));
        var fresh = new Lands(new Land(home.Realm.Seed), new EditBook(), new ClaimBook());
        Assert.All(Enumerable.Range(home.X - 40, House.Wide + 80), x => Assert.True(fresh.At(home.Id, x).Raw.SequenceEqual(home.Lands.At(home.Id, x).Raw)));

        static Tile[][] Rows(Home home) => [.. Enumerable.Range(home.X - 5, House.Wide + 10).Select(x => home.Lands.At(home.Id, x).Raw.ToArray())];
    }

    /// <summary>A building is fresh while somebody comes to it, and grows stale and decays while nobody does.</summary>
    [Fact]
    public void A_visit_keeps_a_building_fresh_and_a_long_absence_grows_its_stale_and_decay()
    {
        var home = new Home();
        Assert.Equal((0, 0), (home.Built.Decay, home.Built.Stale));
        // The visit is kept even when an edit moves the building's first piece before the cycle ends.
        var corner = home.Built.Corner;
        home.Stand(home.Ash);
        home.Lands.Change(home.Id, corner.X + 2, corner.Row - 1, Tile.Wood);
        home.Round();
        Assert.Equal((0, 0), (home.Built.Decay, home.Built.Stale));
        home.Stand(home.Ash, off: -30);
        home.Round();
        Assert.Equal((1, 1), (home.Built.Decay, home.Built.Stale));
        home.Round();
        Assert.Equal((2, 2), (home.Built.Decay, home.Built.Stale));
        // Coming back clears stale without mending decay, and keeps it fresh for the next cycle.
        home.Stand(home.Ash);
        home.Realm.Step();
        Assert.Equal((2, 0), (home.Built.Decay, home.Built.Stale));
        home.Round();
        Assert.Equal((2, 0), (home.Built.Decay, home.Built.Stale));
        // Leaving it again lets decay go on from where it was.
        home.Stand(home.Ash, off: -30);
        home.Round();
        Assert.Equal((3, 1), (home.Built.Decay, home.Built.Stale));
    }

    /// <summary>An edit can move the building's first piece, but its state stays with it.</summary>
    [Fact]
    public void Editing_a_worn_building_keeps_its_state()
    {
        var home = new Home();
        home.Round();
        var old = home.Built;
        var corner = old.Corner;
        Assert.Equal((1, 1), (old.Decay, old.Stale));
        // Add a block on the roof, so the building's first piece is elsewhere.
        home.Lands.Change(home.Id, corner.X + 2, corner.Row - 1, Tile.Wood);
        var edited = home.Built;
        Assert.NotEqual(corner, edited.Corner);
        Assert.Equal((1, 1), (edited.Decay, edited.Stale));
        Assert.Equal((1, 1), (edited.State!.Decay, edited.State.Stale));
        Assert.Single(home.Realm.Edits.StatesIn(home.Id));
        // What it takes to mend is what stands now, not what stood before the edit.
        Assert.Equal(Whole + 1, Assert.Single(Mend.On(home.Land, home.Lands)).Squares);
        // It also keeps its state when every piece is built of something else.
        foreach (var at in edited.Placed.Select(p => p.At).ToArray())
            if (home.Lands.At(home.Id, at.X)[at.Row] == Tile.Wood) home.Lands.Change(home.Id, at.X, at.Row, Tile.Brick);
        var rebuilt = home.Built;
        Assert.Equal((1, 1), (rebuilt.Decay, rebuilt.Stale));
        Assert.Single(home.Realm.Edits.StatesIn(home.Id));
        Assert.Equal(Whole + 1, Assert.Single(Mend.On(home.Land, home.Lands)).Squares);
        // The next unvisited cycle moves the same state on.
        home.Round();
        var fallen = Assert.Single(home.Realm.Edits.StatesIn(home.Id));
        Assert.Equal((2, 2), (fallen.Decay, fallen.Stale));
        Assert.Equal((2, 2), (home.Built.Decay, home.Built.Stale));
    }

    [Fact]
    public void Echoes_of_something_that_has_worn_down_are_worn_down_with_it()
    {
        var home = new Home(isClaimed: false);
        var next = home.Id.Turn(Dial.Water, 1);
        Assert.Equal(Whole, home.Count(Tile.Wood, next));
        home.Round();
        Assert.InRange(home.Count(Tile.Wood, next), 1, Whole - 1);
        home.Round();
        Assert.Equal(0, home.Count(Tile.Wood, next));
        home.Round();
        home.Round();
        Assert.Equal(4, home.Built.Decay);
        var alone = new Lands(new Land(home.Realm.Seed), new EditBook(), new ClaimBook());
        Assert.All(Enumerable.Range(home.X - 40, House.Wide + 80), x => Assert.True(alone.At(next, x).Raw.SequenceEqual(home.Lands.At(next, x).Raw)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Whoever_holds_the_land_can_have_it_all_back_just_as_it_was_for_some_wood_and_some_stone(int rounds)
    {
        var home = new Home();
        var before = home.Packed;
        for (var n = 0; n < rounds; n++) home.Round();
        // The stone is where it always was, whatever there is on top of it.
        Assert.Equal(Tile.ClaimStone, home.Lands.At(home.Id, home.X + 11)[home.Floor - 1]);
        home.StandByStone();
        var mend = Assert.Single(Mend.On(home.Ash.Journey.AtStone!, home.Lands));
        Assert.Equal((rounds, Whole), (mend.Step, mend.Squares));
        var each = (Whole * rounds + Mend.SquaresEach - 1) / Mend.SquaresEach;
        Assert.Equal([(Tile.Wood, each), (Tile.Stone, each)], mend.Needs);

        // Not without the makings.
        var pack = home.Ash.Journey.Pack;
        pack.Add(Tile.Wood, each + 2);
        pack.Add(Tile.Stone, each - 1);
        home.Realm.Mend(home.Ash, mend.At);
        Assert.Equal([new Notice(NoticeKind.MendLacks, A: 0, B: 1)], home.Told);
        pack.Add(Tile.Stone, 1);
        home.Realm.Mend(home.Ash, mend.At);
        Assert.Equal(new Notice(NoticeKind.Mended), home.Told[^1]);
        Assert.Equal((2, 0), (pack[Tile.Wood], pack[Tile.Stone]));
        Assert.Equal(before, home.Packed);
        Assert.Equal((Whole, 0, 0), (home.Count(Tile.Wood), home.Built.Decay, home.Built.Stale));
        Assert.False(Mend.IsAnyOn(home.Land, home.Lands));
        // There is nothing left to pay for.
        home.Realm.Mend(home.Ash, mend.At);
        Assert.Equal(2, pack[Tile.Wood]);
    }

    [Fact]
    public void What_it_takes_can_come_out_of_the_chests_on_the_land()
    {
        var home = new Home();
        home.Lands.Change(home.Id, home.X + 15, home.Floor - 1, Tile.Chest);
        var chest = home.Realm.Chests.At(home.Id, home.X + 15, home.Floor - 1, Tile.Chest);
        chest.Add(Tile.Stone, 40);
        chest.Add(Tile.Gold, 9);
        home.Round();
        home.Round();
        // A chest stays where it is, with all that is in it.
        Assert.Equal(Tile.Chest, home.Lands.At(home.Id, home.X + 15)[home.Floor - 1]);
        var mend = Assert.Single(Mend.On(home.Land, home.Lands));
        home.Ash.Journey.Pack.Add(Tile.Wood, 40);
        home.Ash.Journey.Pack.Add(Tile.Stone, 1);
        home.StandByStone();
        home.Realm.Mend(home.Ash, mend.At);
        var each = mend.Needs[0].Count;
        Assert.Equal((40 - each, 0, 41 - each, 9), (home.Ash.Journey.Pack[Tile.Wood], home.Ash.Journey.Pack[Tile.Stone], chest.Holds[Tile.Stone], chest.Holds[Tile.Gold]));
        Assert.Equal((0, 0), (home.Built.Decay, home.Built.Stale));
    }

    [Fact]
    public void Only_somebody_at_their_own_stone_can_mend_and_a_teammate_is_one_of_those()
    {
        var home = new Home();
        var birch = Any.Enter(home.Realm, "birch");
        home.Round();
        var at = home.Built.Corner;
        foreach (var who in new[] { home.Ash, birch })
        {
            who.Journey.Pack.Add(Tile.Wood, 20);
            who.Journey.Pack.Add(Tile.Stone, 20);
        }
        home.Stand(birch);
        Assert.Null(birch.Journey.AtStone);
        home.Realm.Mend(birch, at);
        home.Stand(home.Ash, off: 12);
        Assert.Null(home.Ash.Journey.AtStone);
        home.Realm.Mend(home.Ash, at);
        Assert.Equal((1, 20, 20), (home.Built.Decay, home.Ash.Journey.Pack[Tile.Wood], birch.Journey.Pack[Tile.Wood]));
        home.Realm.TeamUp(home.Ash, "birch");
        home.Realm.TeamUp(birch, "ash");
        home.Told.Clear();
        home.Realm.Mend(birch, at with { X = at.X + 1 });
        Assert.Equal(1, home.Built.Decay);
        home.Realm.Mend(birch, at);
        Assert.Equal(0, home.Built.Decay);
        Assert.Equal([new Notice(NoticeKind.Mended, "birch")], home.Told);
    }

    [Fact]
    public void Mending_hands_back_what_was_built_over_it()
    {
        var home = new Home();
        home.Round();
        home.Round();
        var (x, row) = (home.X, home.Floor);
        home.Lands.Change(home.Id, x + 6, row - 2, Tile.Brick);
        home.Lands.Change(home.Id, x + 1, row - 5, Tile.Lamp);
        home.Lands.Change(home.Id, x + 4, row - 1, Tile.Chest);
        // Not where the house is, so it is none of its business. The chest stays, though it is in the way.
        home.Lands.Change(home.Id, x + 28, row - 4, Tile.Stone);
        home.Lands.Fit(home.Id, x + 5, row - 3, Fitting.Of(Part.Button, hasWire: true, hasWall: true));
        home.StandByStone();
        var pack = home.Ash.Journey.Pack;
        pack.Add(Tile.Wood, 40);
        pack.Add(Tile.Stone, 40);
        home.Realm.Mend(home.Ash, Assert.Single(Mend.On(home.Land, home.Lands)).At);
        Assert.Equal((1, 1, 1, 1, 1), (pack[Tile.Brick], pack[Tile.Lamp], pack[Part.Button], pack[Part.Wire], pack[Part.BackWall]));
        Assert.Equal((Tile.Chest, Tile.Stone, Tile.Air), (Of(4, -1), Of(28, -4), Of(6, -2)));
        Assert.True(home.Lands.At(home.Id, x + 5).FittingAt(row - 3).IsNothing);
        Assert.Equal(Whole, home.Count(Tile.Wood));

        Tile Of(int off, int down) => home.Lands.At(home.Id, x + off)[row + down];
    }

    [Fact]
    public void Machines_and_wires_go_with_what_they_are_built_into_and_come_back_with_it()
    {
        var room = new Room();
        var lift = room.Elevator();
        room.Fit(Part.GroundTrack, 20, 0);
        room.Fit(Part.GroundTrack, 21, 0);
        room.Fit(Part.GroundTrack, 22, 0);
        Assert.True(room.Put(Tile.Cart, 21, 0) && room.Put(Tile.Chest, 21, 1));
        var cart = room.Lands.Machines.All.Single(m => m.Kind == MachineKind.Cart);
        room.Fuel(cart, 7);
        room.Realm.Chests.On(cart, (0, -1), cart.Motion.At).Add(Tile.Gold, 5);
        var pieces = Pieces();
        var stone = room.At(5, 0);
        room.Lands.Change(Any.Middle, stone.X, stone.Row, Tile.ClaimStone);
        var packed = room.Realm.Edits.Pack(Any.Middle);
        Assert.Equal(ClaimOutcome.Granted, room.Realm.Claims.Place("ash", Any.Middle, stone.X, stone.Row));

        Round();
        // The first time, all of it goes on working.
        Assert.Equal(pieces, Pieces());
        Round();
        Assert.Empty(room.Lands.Machines.All);
        Assert.Empty(room.Realm.Edits.FittingsIn(Any.Middle));
        // What was in them is at the foot of the stone.
        var heap = Assert.Single(room.Realm.Bundles);
        Assert.Equal(("ash", Land.Around(stone.X) + 0.5), (heap.Whose, heap.X));
        Assert.Equal((57, 5), (heap.Holds.Single(h => h.Item == Tile.Coal).Count, heap.Holds.Single(h => h.Item == Tile.Gold).Count));

        // It is kept in a save with everything that ran on it.
        using var stream = new MemoryStream();
        SavedRealm.Write(stream, room.Realm);
        stream.Position = 0;
        var again = SavedRealm.Read(stream);
        Assert.Equal(room.Realm.Edits.Pack(Any.Middle), again.Edits.Pack(Any.Middle));
        foreach (var realm in new[] { again, room.Realm })
        {
            var ash = realm == again ? Any.Enter(again, "ash") : room.Ash;
            ash.Journey.Curtain.Jump(Any.Middle, stone.X);
            ash.Journey.Body.State = new BodyState(stone.X + 0.5, stone.Row, 0, 0, true, 1);
            ash.Journey.Pack.Add(Tile.Wood, 200);
            ash.Journey.Pack.Add(Tile.Stone, 200);
            realm.Mend(ash, Assert.Single(Mend.On(ash.Journey.AtStone!, realm.Lands)).At);
            Assert.Equal(packed, realm.Edits.Pack(Any.Middle));
            Assert.Equal(pieces, realm.Lands.Machines.All.OrderBy(m => m.Kind).Select(m => (m.Kind, m.Motion.At, string.Join(' ', m.Pieces.OrderBy(p => p.Key).Select(p => $"{p.Key} {p.Value}")))));
        }
        // It has no power until somebody puts coal in it, and then it is as good as new.
        room.Realm.Chests.In(Any.Middle, room.At(15, 0), StoreKind.Burner).Add(Tile.Coal, 20);
        room.Stand(room.Ash, 12.5);
        room.Run(0.2);
        room.Realm.Work(room.Ash, room.At(14, 0));
        room.Run(8);
        var risen = room.Lands.Machines.All.Single(m => m.Kind == MachineKind.Platform);
        Assert.Equal((room.At(10, 12), true), (risen.Motion.At, risen.Number > Math.Max(lift.Number, cart.Number)));

        void Round()
        {
            room.Stand(room.Ash, -100);
            room.Realm.DarknessKept = new DarknessState(new BlightState(95, 95), 1e-9);
            room.Realm.Step();
            Assert.True(room.Realm.HurtHeart(5, "ash"));
        }

        (MachineKind, Spot, string)[] Pieces() => [.. room.Lands.Machines.All.OrderBy(m => m.Kind).Select(m => (m.Kind, m.Motion.At, string.Join(' ', m.Pieces.OrderBy(p => p.Key).Select(p => $"{p.Key} {p.Value}"))))];
    }

    [Fact]
    public void A_new_house_right_beside_a_sinking_mound_keeps_its_rooms()
    {
        var home = new Home();
        home.Round();
        home.Round();
        // Next to it, or even in front of its door, whoever comes back can build again.
        var (x, floor) = (home.X - 9, home.Lands.At(home.Id, home.X - 5).Surface);
        for (var c = 0; c < 9; c++) for (var r = 0; r < 7; r++) home.Lands.Change(home.Id, x + c, floor - r, c is 0 or 8 || r is 0 or 6 ? Tile.Brick : Tile.Air);
        var before = home.Realm.Edits.In(home.Id).OrderBy(e => (e.X, e.Row)).ToArray();
        home.Round();
        Assert.Equal([1, 3], home.Lands.BuildingsIn(home.Id).Select(b => b.Decay).Order());
        Assert.Equal(before, home.Realm.Edits.In(home.Id).OrderBy(e => (e.X, e.Row)));
    }

    /// <summary>However strange it is, nothing is lost for good while there is anything left of it.</summary>
    [Fact]
    public void Mending_restores_any_building_shape() =>
        Gen.Select(Gen.Int[0, 100_000], Gen.Int[1, 4]).Sample((seed, rounds) =>
        {
            var (realm, ash, before) = Prepare(seed, rounds);
            var lands = realm.Lands;
            // Packed and unpacked, it is the same as it was, building states and all.
            var copy = new EditBook();
            Assert.True(copy.TryUnpack(Any.Middle, realm.Edits.Pack(Any.Middle)));
            Assert.Equal(realm.Edits.Pack(Any.Middle), copy.Pack(Any.Middle));
            foreach (var mend in Mend.On(ash.Journey.AtStone!, lands)) realm.Mend(ash, mend.At);
            Assert.False(Mend.IsAnyOn(ash.Journey.AtStone!, lands));
            Assert.Equal(before, realm.Edits.Pack(Any.Middle));
        }, iter: 60);

    /// <summary>Two overlapping buildings keep their own decay state when one of them is mended.</summary>
    [Fact]
    public void Overlapping_buildings_keep_their_own_decay_states()
    {
        // CsCheck seed 8wbOp7wdZCH6 gave this case in Mending_restores_any_building_shape: seed 18431, one round.
        var (realm, ash, before) = Prepare(18431, 1);
        var lands = realm.Lands;
        var buildings = lands.BuildingsIn(Any.Middle).OrderBy(b => (b.Corner.X, b.Corner.Row)).ToList();
        Assert.Equal(2, buildings.Count);
        Assert.All(buildings, b => Assert.Equal(1, b.Decay));
        var (first, second) = (buildings[0], buildings[1]);
        Assert.NotEqual(first.Corner, second.Corner);
        var secondState = second.State!;
        Assert.NotNull(secondState);
        // Mending the first building leaves the second one's state with the second building.
        realm.Mend(ash, first.Corner);
        var remaining = Assert.Single(lands.BuildingsIn(Any.Middle), b => b.Decay > 0);
        Assert.Equal(second.Corner, remaining.Corner);
        Assert.Same(secondState, remaining.State);
        Assert.Equal(second.Corner, Assert.Single(Mend.On(ash.Journey.AtStone!, lands)).At);
        realm.Mend(ash, second.Corner);
        Assert.False(Mend.IsAnyOn(ash.Journey.AtStone!, lands));
        Assert.Equal(before, realm.Edits.Pack(Any.Middle));
    }

    /// <summary>Makes a random mixture of pieces and fittings, lets the darkness take it, and gets its owner to the stone.</summary>
    private static (Realm Realm, Traveller Ash, byte[] Before) Prepare(int seed, int rounds)
    {
        var random = new Random(seed);
        var realm = Any.NewRealm(Any.Middle, 0);
        var lands = realm.Lands;
        var x = House.LevelGround(lands, Any.Middle, 20 + random.Next(1500));
        var ground = lands.At(Any.Middle, x).Surface;
        for (var n = 0; n < 9; n++)
        {
            var (left, top, wide, tall, tile) = (x + random.Next(-12, 12), ground + random.Next(-12, 6), random.Next(1, 12), random.Next(1, 6), new[] { Tile.Air, Tile.Wood, Tile.Brick, Tile.Lamp, Tile.Door }[random.Next(5)]);
            for (var c = 0; c < wide; c++) for (var r = 0; r < tall; r++) lands.Change(Any.Middle, left + c, top + r, tile);
        }
        for (var n = 0; n < 12; n++) lands.Fit(Any.Middle, x + random.Next(-12, 12), ground + random.Next(-12, 6), Fitting.Of(random.Next(2) == 0 ? Part.Button : Part.None, random.Next(2) == 0, hasWall: true));
        var ash = Any.Enter(realm, "ash");
        realm.Claims.Place("ash", Any.Middle, x, ground - 1);
        realm.Claims.Grow("ash", 60);
        var before = realm.Edits.Pack(Any.Middle);
        for (var n = 0; n < rounds; n++)
        {
            realm.DarknessKept = new DarknessState(new BlightState(95, 95), 1e-9);
            realm.Step();
            Assert.True(realm.HurtHeart(5, "ash"));
        }
        ash.Journey.Curtain.Jump(Any.Middle, x);
        ash.Journey.Body.State = new BodyState(x + 0.5, ground, 0, 0, true, 1);
        ash.Journey.Pack.Add(Tile.Wood, 5000);
        ash.Journey.Pack.Add(Tile.Stone, 5000);
        return (realm, ash, before);
    }

    [Fact]
    public void A_pending_visit_is_saved_with_a_building_that_has_no_state_yet()
    {
        var home = new Home();
        home.Stand(home.Ash);
        home.Realm.Step();
        using var stream = new MemoryStream();
        SavedRealm.Write(stream, home.Realm);
        var again = SavedRealm.Read(new MemoryStream(stream.ToArray()));
        // Only somebody far away is in the realm that was read back.
        Any.Enter(again, "birch");
        Round(again);
        Assert.Equal((0, 0), (Assert.Single(again.Lands.BuildingsIn(home.Id)).Decay, Assert.Single(again.Lands.BuildingsIn(home.Id)).Stale));
        Round(again);
        Assert.Equal((1, 1), (Assert.Single(again.Lands.BuildingsIn(home.Id)).Decay, Assert.Single(again.Lands.BuildingsIn(home.Id)).Stale));

        static void Round(Realm realm)
        {
            realm.DarknessKept = new DarknessState(new BlightState(Blight.Most - 1, Blight.Most - 1), 1e-9);
            realm.Step();
            Assert.True(realm.HurtHeart(5, "ash"));
        }
    }

    [Fact]
    public void A_visit_to_a_worn_building_is_saved_too()
    {
        var home = new Home();
        home.Round();
        home.Stand(home.Ash);
        home.Realm.Step();
        Assert.Equal((1, 0, true), (home.Built.Decay, home.Built.Stale, home.Built.State!.Visited));
        using var stream = new MemoryStream();
        SavedRealm.Write(stream, home.Realm);
        var again = SavedRealm.Read(new MemoryStream(stream.ToArray()));
        Any.Enter(again, "birch");
        Round(again);
        var kept = Assert.Single(again.Lands.BuildingsIn(home.Id));
        Assert.Equal((1, 0, false), (kept.Decay, kept.Stale, kept.State!.Visited));
        Round(again);
        kept = Assert.Single(again.Lands.BuildingsIn(home.Id));
        Assert.Equal((2, 1), (kept.Decay, kept.Stale));

        static void Round(Realm realm)
        {
            realm.DarknessKept = new DarknessState(new BlightState(Blight.Most - 1, Blight.Most - 1), 1e-9);
            realm.Step();
            Assert.True(realm.HurtHeart(5, "ash"));
        }
    }

    [Fact]
    public void A_building_at_the_surface_above_a_deep_keep_still_wears_down()
    {
        var keep = Any.Under(SiteKind.DemonFortress, 1)[0];
        var realm = Any.NewRealm(keep.Dimension, 0);
        var lands = realm.Lands;
        var floor = lands.At(keep.Dimension, keep.Middle).Surface;
        for (var c = -3; c <= 3; c++)
            for (var up = 1; up <= 4; up++) lands.Change(keep.Dimension, keep.Middle + c, floor - up, Tile.Wood);
        Any.Enter(realm, "ash");
        realm.DarknessKept = new DarknessState(new BlightState(Blight.Most - 1, Blight.Most - 1), 1e-9);
        realm.Step();
        Assert.True(realm.HurtHeart(5, "ash"));
        Assert.Equal((1, 1), (Assert.Single(lands.BuildingsIn(keep.Dimension)).Decay, Assert.Single(lands.BuildingsIn(keep.Dimension)).Stale));
    }

    [Fact]
    public void Everybody_is_told_when_the_corruption_gets_to_their_home_and_afterwards_that_there_is_something_to_mend()
    {
        var home = new Home();
        home.Realm.DarknessKept = new DarknessState(new BlightState(90, 90), 1);
        Run(home.Realm, 3);
        Assert.Single(home.Told, n => n.Kind == NoticeKind.HomeOvertaken);
        Assert.DoesNotContain(home.Told, n => n.Kind == NoticeKind.HomeWorn);
        home.Round(90, isDrawnBack: false);
        // It has to have drawn back first.
        Run(home.Realm, 12);
        Assert.Equal(new Notice(NoticeKind.HomeWorn, A: 1, B: 1), Assert.Single(home.Told, n => n.Kind is NoticeKind.HomeWorn or NoticeKind.HomeOvertaken));
        // And again when they come back to it another day.
        home.Realm.Leave(home.Ash);
        var again = Any.Enter(home.Realm, "ash");
        var told = new List<Notice>();
        home.Realm.Told += (t, notice) => { if (t == again) told.Add(notice); };
        Run(home.Realm, 3);
        Assert.Single(told, n => n.Kind == NoticeKind.HomeWorn);
    }

    private static void Run(Realm realm, double seconds)
    {
        for (var n = 0; n < seconds * 60; n++) realm.Step();
    }

    [Fact]
    public void Changes_with_building_state_in_them_are_refused_if_they_are_damaged()
    {
        var home = new Home();
        home.Round();
        home.Lands.Change(home.Id, home.X + 200, home.Floor, Tile.Stone);
        home.Round();
        var good = home.Packed;
        Assert.True(new EditBook().TryUnpack(home.Id, good));
        for (var n = 0; n < good.Length; n += 1 + n / 50) Assert.False(new EditBook().TryUnpack(home.Id, good[..n]));
        // The state follows the changes and fittings: decay, stale, visited, then its squares and walls.
        var at = 20 + 5 * home.Realm.Edits.In(home.Id).Count();
        Assert.Equal((2, 2, 0), (good[at], good[at + 1], good[at + 2]));
        foreach (var wrong in new byte[] { 0, 1, 5 })
        {
            var bad = good.ToArray();
            bad[at] = wrong;
            Assert.False(new EditBook().TryUnpack(home.Id, bad));
        }
        foreach (var wrong in new byte[] { 2, 255 })
        {
            var bad = good.ToArray();
            bad[at + 2] = wrong;
            Assert.False(new EditBook().TryUnpack(home.Id, bad));
        }
    }
}
