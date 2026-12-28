using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

public class ModeTests
{
    private static readonly Item Spear = new(Gear.Spear, Grade.Copper);

    [Theory]
    [InlineData(Mode.Normal)]
    [InlineData(Mode.Hardcore)]
    public void What_falling_costs_depends_on_the_world(Mode mode)
    {
        var realm = Any.NewRealm(mode: mode);
        var (ash, birch) = (Any.Enter(realm, "ash"), Any.Enter(realm, "birch"));
        ash.Journey.Pack.Add(Tile.Gold, 4);
        ash.Journey.Pack.Add(Spear);
        var told = new List<(string Who, NoticeKind Kind)>();
        realm.Told += (t, notice) => told.Add((t.Name, notice.Kind));
        birch.Journey.Body.State = birch.Journey.Body.State with { X = 30 };
        BringDown(realm, ash);
        Assert.Equal(1, ash.Journey.Has(Tile.ClaimStone));
        if (mode == Mode.Normal)
        {
            Assert.Equal((4, 1, 0), (ash.Journey.Pack[Tile.Gold], ash.Journey.Pack[Spear], realm.Bundles.Count));
            return;
        }
        Assert.Empty(ash.Journey.Pack.Counts);
        Assert.Contains(("ash", NoticeKind.Dropped), told);
        var bundle = Assert.Single(realm.Bundles);
        Assert.True(realm.Lands.At(bundle.Dimension, (int)Math.Floor(bundle.X))[(int)bundle.Feet].IsSolid(), "it lies on the ground");
        Assert.Contains(realm.Around(birch), s => s.IsBundle && s.Name == "ash");

        // It isn't theirs until they come back for it, and it is anyone's before that.
        realm.PickUp(ash);
        realm.PickUp(birch);
        Assert.Single(realm.Bundles);
        birch.Journey.Body.State = birch.Journey.Body.State with { X = bundle.X, Feet = bundle.Feet };
        realm.PickUp(birch);
        Assert.Empty(realm.Bundles);
        Assert.Equal((4, 1), (birch.Journey.Pack[Tile.Gold], birch.Journey.Pack[Spear]));
        Assert.Contains(("birch", NoticeKind.Found), told);
    }

    [Fact]
    public void Leaving_the_moment_you_fall_saves_nothing()
    {
        var realm = Any.NewRealm(mode: Mode.Hardcore);
        var ash = Any.Enter(realm, "ash");
        ash.Journey.Pack.Add(Tile.Gold, 4);
        BringDown(realm, ash, wake: false);
        Assert.True(ash.Journey.Fallen > 0);
        realm.Leave(ash);

        // Even through a save, everything stays where it fell and they wake where they would have.
        var to = new MemoryStream();
        SavedRealm.Write(to, realm);
        to.Position = 0;
        var back = SavedRealm.Read(to);
        Assert.Equal(Mode.Hardcore, back.Mode);
        var again = Any.Enter(back, "ash");
        Assert.Equal(Town.Dimension, again.Journey.Here);
        Assert.Empty(again.Journey.Pack.Counts);
        var (before, after) = (Assert.Single(realm.Bundles), Assert.Single(back.Bundles));
        Assert.Equal((before.Whose, before.Dimension, before.X, before.Feet), (after.Whose, after.Dimension, after.X, after.Feet));
        Assert.Equal(before.Holds, after.Holds);
    }

    [Fact]
    public void In_a_normal_world_only_the_holder_can_break_what_is_on_claimed_land() =>
        Gen.Select(Gen.Int[-60, 60], Gen.Enum<Mode>()).Sample((off, mode) =>
        {
            var claims = new ClaimBook { Mode = mode };
            claims.Place("birch", Any.Middle, 500, 300);
            var inside = Math.Abs(off) <= ClaimBook.FirstReach;
            Assert.True(claims.MayDig("birch", Any.Middle, 500 + off));
            Assert.Equal(!inside || mode == Mode.Hardcore, claims.MayDig("ash", Any.Middle, 500 + off));
            Assert.True(claims.MayDig("ash", Any.Middle.Turn(Dial.Grass, 1), 500 + off));
            Assert.Equal(!inside, claims.MayBuild("ash", Any.Middle, 500 + off));
        });

    [Theory]
    [InlineData(Mode.Normal)]
    [InlineData(Mode.Hardcore)]
    public void A_claim_keeps_the_peace_only_in_a_normal_world(Mode mode)
    {
        var realm = Any.NewRealm(mode: mode);
        var (ash, birch) = (Any.Enter(realm, "ash"), Any.Enter(realm, "birch"));
        realm.Claims.Place("birch", Any.Middle, 0, 200);
        for (var n = 0; n < 40; n++) realm.Act(ash, new Intent { Strike = new Spot(birch.Journey.Body.Column, (int)birch.Journey.Body.Waist) });
        Assert.Equal(mode == Mode.Normal, birch.Journey.Health == Character.UsualHealth);
    }

    [Fact]
    public void Someone_shut_in_on_anothers_land_can_always_be_let_out()
    {
        var realm = Any.NewRealm();
        var ash = Any.Enter(realm, "ash");
        realm.ShowOut(ash);
        Assert.Equal(0, ash.Journey.Body.Column);
        realm.Claims.Place("birch", Any.Middle, 10, 200);
        // Birch's neighbour begins where birch ends, so out means past them both.
        realm.Claims.Place("cedar", Any.Middle, -40, 200);
        realm.ShowOut(ash);
        Assert.Null(ash.Journey.Ground);
        Assert.Equal(Any.Middle, ash.Journey.Here);
        Assert.False(ash.Journey.TileAt(ash.Journey.Body.Column, (int)ash.Journey.Body.Feet - 1).IsSolid());

        // On their own land, and wherever walls can be broken, nobody is moved.
        var hard = Any.NewRealm(mode: Mode.Hardcore);
        var elm = Any.Enter(hard, "elm");
        hard.Claims.Place("birch", Any.Middle, 10, 200);
        hard.ShowOut(elm);
        Assert.Equal(0, elm.Journey.Body.Column);
        var mine = Any.NewRealm();
        var oak = Any.Enter(mine, "oak");
        mine.Claims.Place("oak", Any.Middle, 10, 200);
        mine.ShowOut(oak);
        Assert.Equal(0, oak.Journey.Body.Column);
    }

    [Fact]
    public void A_door_opens_to_whoever_holds_the_land_and_to_no_beast()
    {
        Assert.True(Passes(holder: null));
        Assert.True(Passes(holder: "ash"));
        Assert.False(Passes(holder: "birch"));

        var (_, _, _, lands) = Any.NewJourney();
        var floor = Hall(lands);
        var beast = new Beast(1, BeastKind.Tusker, Any.Middle, 1.5, floor);
        for (var n = 0; n < 200; n++) beast.Body.Step((x, row) => lands.At(Any.Middle, x)[row], 1, true, false, Journey.Tick);
        Assert.True(beast.Body.X < 6);

        static bool Passes(string? holder)
        {
            var (journey, _, claims, lands) = Any.NewJourney(x: 1);
            var floor = Hall(lands);
            if (holder is not null) claims.Place(holder, Any.Middle, 5, 200);
            journey.Correct(new BodyState(1.5, floor, 0, 0, true, 1), journey.Curtain.State);
            for (var n = 0; n < 200; n++) journey.Step(new Intent { Walk = 1 }, Journey.Tick);
            return journey.Body.X > 8;
        }
    }

    [Fact]
    public void A_ladder_is_climbed_held_and_come_down()
    {
        var (journey, _, _, lands) = Any.NewJourney(x: 1);
        var floor = Hall(lands, door: false);
        // Up through a hole one square wide in a floor eight squares above.
        for (var x = -4; x < 16; x++) lands.Change(Any.Middle, x, floor - 8, x == 3 ? Tile.Air : Tile.Stone);
        for (var row = floor - 8; row < floor; row++) lands.Change(Any.Middle, 3, row, Tile.Ladder);
        journey.Correct(new BodyState(4, floor, 0, 0, true, 1), journey.Curtain.State);
        Run(30, new Intent { Jump = true });
        var held = journey.Body.Feet;
        Assert.InRange(held, floor - 6, floor - 3);
        Run(60, new Intent());
        Assert.Equal(held, journey.Body.Feet, 0.2);
        Run(10, new Intent { Down = true });
        Assert.True(journey.Body.Feet > held + 0.5);
        Run(70, new Intent { Jump = true });
        Run(40, new Intent { Jump = true, Walk = 1 });
        Run(60, new Intent());
        Assert.Equal(floor - 8, journey.Body.Feet);
        Assert.True(journey.Body.Grounded);

        // And down again from on top of the hole, which is too narrow to fall through.
        while (journey.Body.X > 3.4) journey.Step(new Intent { Walk = -0.5f }, Journey.Tick);
        Run(60, new Intent());
        Assert.Equal(floor - 8, journey.Body.Feet);
        Run(90, new Intent { Down = true });
        Assert.Equal(floor, journey.Body.Feet);

        void Run(int ticks, Intent want)
        {
            for (var n = 0; n < ticks; n++) journey.Step(want, Journey.Tick);
        }
    }

    [Fact]
    public void Nobody_can_squeeze_out_of_a_sealed_room_however_it_is_furnished() =>
        Gen.Select(Gen.Int[0, 9].Array[100], Gen.Int[0, 11].Array[20, 60]).Sample((fill, moves) =>
        {
            const int size = 10;
            Tile At(int x, int row) => x is < 0 or >= size || row is < 0 or >= size ? Tile.Bedrock
                : x < 2 && row >= size - 3 ? Tile.Air : fill[row * size + x] switch { < 4 => Tile.Air, < 7 => Tile.Ladder, _ => Tile.Stone };
            var body = new Body(1, size);
            foreach (var move in moves)
                for (var n = 0; n < 15; n++)
                {
                    body.Step(At, move % 3 - 1, false, move / 3 % 2 == 1, Journey.Tick, move / 6 == 1);
                    Assert.True(body.X is > 0 and < size && body.Feet is > 0 and < size + 1e-6, $"{body.X}, {body.Feet}");
                    Assert.False(At(body.Column, (int)Math.Ceiling(body.Feet - 1e-6) - 1).IsSolid());
                }
        }, iter: 2000);

    [Fact]
    public void A_door_is_still_a_way_in_when_it_has_worn_down_to_a_cave()
    {
        var (_, _, _, lands) = Any.NewJourney();
        var x = House.LevelGround(lands, Any.Middle);
        var floor = House.Build(lands, Any.Middle, x);
        var open = Any.Middle.Turn(Dial.Grass, 2);
        var before = Enumerable.Range(floor - 3, 3).Count(row => lands.At(open, x + 2)[row].IsSolid());
        // The plan's doorway is the three squares at its left, above the floor.
        for (var row = floor - 3; row < floor; row++) lands.Change(Any.Middle, x + 1, row, Tile.Door);
        Assert.Equal(Tile.Door, lands.At(Any.Click(Any.Middle, Dial.Grass), x + 1).Raw.ToArray().FirstOrDefault(t => t == Tile.Door));
        Assert.DoesNotContain(Tile.Door, lands.At(open, x + 1).Raw.ToArray());
        Assert.Equal(before, Enumerable.Range(floor - 3, 3).Count(row => lands.At(open, x + 2)[row].IsSolid()));
    }

    /// <summary>A level hall with a stone wall across it and a door in the wall. Returns the row to stand on.</summary>
    private static int Hall(Lands lands, bool door = true)
    {
        const int floor = 260;
        for (var x = -6; x < 18; x++)
        {
            for (var row = floor - 14; row < floor; row++) lands.Change(Any.Middle, x, row, x == 6 && door ? row >= floor - 3 ? Tile.Door : Tile.Stone : Tile.Air);
            lands.Change(Any.Middle, x, floor, Tile.Stone);
        }
        return floor;
    }

    private static void BringDown(Realm realm, Traveller t, bool wake = true)
    {
        for (var n = 0; n < 60 * 60 && t.Journey.Fallen <= 0; n++)
        {
            if (n % 120 == 0) realm.Loose(BeastKind.Husk, Any.Middle, t.Journey.Body.X + 1, t.Journey.Body.Feet);
            realm.Act(t, new Intent());
            realm.Step();
        }
        for (var n = 0; n < 60 * 4 && wake; n++) realm.Act(t, new Intent());
    }
}
