using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Xunit.Abstractions;

namespace Shadows.Core.Tests;

/// <summary>A house; a house again; a cave with house in it; a smaller cave; a hill; flat land.</summary>
public class EchoTests(ITestOutputHelper output)
{
    private const int Margin = 30;

    /// <summary>What stands where the house is, in one dimension.</summary>
    private sealed record Look(int Wood, int Roomy, double Rise, int Changed);

    private static (Lands Lands, EditBook Edits, ClaimBook Claims, int X, int Floor) Built(DimensionId? at = null)
    {
        var (edits, claims) = (new EditBook(), new ClaimBook());
        var lands = new Lands(Any.Wilds, edits, claims);
        var x = House.LevelGround(lands, at ?? Any.Middle);
        return (lands, edits, claims, x, House.Build(lands, at ?? Any.Middle, x));
    }

    private static Look LookAt(Lands lands, DimensionId id, int x, int floor)
    {
        var survey = Any.Land.Survey(id);
        var (wood, changed) = (0, 0);
        var rise = 0.0;
        var columns = Enumerable.Range(x - Margin, House.Wide + 2 * Margin).Select(c => (Now: lands.At(id, c), Natural: Any.Land.Raise(survey, c))).ToArray();
        foreach (var (now, natural) in columns)
            for (var row = 0; row < Column.Height; row++)
            {
                if (now[row] == Tile.Wood) wood++;
                if (now[row] != natural[row]) changed++;
            }
        foreach (var (now, natural) in columns[Margin..^Margin])
            rise += (double)(natural.Surface - Enumerable.Range(0, Column.Height).First(r => now[r].IsSolid())) / House.Wide;
        // Places a person could stand with a roof over them.
        var roomy = 0;
        for (var c = Margin; c < Margin + House.Wide - 1; c++)
            for (var row = floor - 24; row < floor + 12; row++)
                if (Enumerable.Range(0, 6).All(n => columns[c + n % 2].Now[row - n / 2] == Tile.Air) && Enumerable.Range(3, 14).Any(n => columns[c].Now[row - n].IsSolid()) && columns[c].Now[row + 1].IsSolid()) roomy++;
        return new Look(wood, roomy, rise, changed);
    }

    [Fact]
    public void A_house_wears_away_step_by_step_into_flat_land()
    {
        // Where Air and Caves are, there is no island overhead to be taken for the roof, and no cave below for a room.
        var home = DimensionId.Parse("7C77-777D-7777");
        var (lands, _, _, x, floor) = Built(home);
        var whole = House.Squares().Count(s => s.Tile == Tile.Wood);
        foreach (var dial in Enum.GetValues<Dial>())
            foreach (var way in new[] { 1, -1 })
            {
                var looks = Enumerable.Range(0, 6).Select(n => LookAt(lands, home.Turn(dial, n * way), x, floor)).ToArray();
                if (way == 1) output.WriteLine($"{dial,-7} " + string.Join("  |  ", looks.Select(l => $"wood {l.Wood,2} room {l.Roomy,2} rise {l.Rise,4:0.0}")));
                var why = $"{dial} {way}";
                Assert.True(looks[0].Wood == whole && looks[1].Wood == whole, $"{why}: next door it is still the house");
                Assert.True(looks[1].Roomy >= looks[0].Roomy - 3, $"{why}: next door the rooms are still there");
                Assert.True(looks[2].Wood > whole * 0.2 && looks[2].Wood < whole * 0.7, $"{why}: two away some of the woodwork is left: {looks[2].Wood}");
                Assert.True(looks[2].Roomy > 6 && looks[2].Rise > 3, $"{why}: two away it is a cave in a mound");
                Assert.True(looks[3].Wood == 0 && looks[3].Roomy > 0 && looks[3].Roomy < looks[2].Roomy, $"{why}: three away the cave is smaller and bare: {looks[3]}");
                Assert.True(looks[4].Wood == 0 && looks[4].Roomy == 0 && looks[4].Rise > 1.5, $"{why}: four away it is a hill: {looks[4]}");
                Assert.True(looks[5].Changed == 0, $"{why}: five away nobody was ever here");
            }
    }

    [Fact]
    public void A_hill_has_no_pits_you_could_fall_down()
    {
        var (lands, _, _, x, _) = Built();
        for (var clicks = 2; clicks <= 4; clicks++)
        {
            var tops = Enumerable.Range(x - 20, House.Wide + 40).Select(c => lands.At(Any.Middle.Turn(Dial.Grass, clicks), c).Surface).ToArray();
            for (var n = 1; n < tops.Length - 1; n++) Assert.False(tops[n] > tops[n - 1] && tops[n] > tops[n + 1], $"{clicks} clicks: a pit at {n - 20}");
        }
    }

    [Fact]
    public void Clicks_along_different_dials_add_up()
    {
        var (lands, _, _, x, floor) = Built();
        var oneEach = Any.Middle.Turn(Dial.Grass, 1).Turn(Dial.Air, -1).Turn(Dial.Ore, 1);
        Assert.Equal(0, LookAt(lands, oneEach, x, floor).Wood);
        Assert.True(LookAt(lands, oneEach, x, floor).Roomy > 0);
        Assert.Equal(0, LookAt(lands, oneEach.Turn(Dial.Soil, 2), x, floor).Changed);
    }

    [Fact]
    public void An_echo_can_be_walked_into()
    {
        // How the ground lies at the door is up to the place, so this goes to a good many. Where it is higher, people walk over.
        const int places = 24;
        var (within, x) = (new int[4], 0);
        for (var place = 0; place < places; place++)
        {
            var (edits, claims) = (new EditBook(), new ClaimBook());
            var lands = new Lands(Any.Wilds, edits, claims);
            x = House.LevelGround(lands, Any.Middle, x + House.Wide);
            House.Build(lands, Any.Middle, x);
            for (var clicks = 0; clicks <= 3; clicks++)
            {
                var journey = new Journey("ash", lands, claims, Any.Middle.Turn(Dial.Grass, clicks), x - 6);
                var goal = x + (clicks == 3 ? 5 : 8);
                for (var n = 0; n < 60 * 8 && journey.Body.Column < goal; n++) journey.Step(new Intent { Walk = 0.7f, Jump = n % 50 < 10 && journey.Body.SpeedX == 0 }, 1 / 60.0);
                if (journey.Body.Column >= goal && Enumerable.Range(3, 14).Any(n => journey.TileAt(journey.Body.Column, (int)journey.Body.Feet - n).IsSolid())) within[clicks]++;
            }
        }
        output.WriteLine($"of {places} houses, walked into {string.Join(", ", within)}");
        Assert.All(within, count => Assert.True(count > places / 4));
    }

    [Fact]
    public void An_echo_is_worth_nothing_dug_up()
    {
        var (lands, edits, claims, x, floor) = Built();
        var next = Any.Middle.Turn(Dial.Grass, 1);
        var journey = new Journey("ash", lands, claims, next, x - 3);
        for (var n = 0; n < 60; n++) journey.Step(new Intent(), 1 / 60.0);
        var spot = Enumerable.Range(floor - 8, 12).Select(row => new Spot(x + 1, row)).First(s => journey.TileAt(s.X, s.Row) == Tile.Wood && journey.CanDig(s));
        Assert.True(journey.ColumnAt(spot.X).IsEcho(spot.Row));
        var dug = false;
        for (var n = 0; n < 60 && !dug; n++)
        {
            journey.Step(new Intent { Dig = spot }, 1 / 60.0);
            dug = journey.DugEcho;
        }
        Assert.True(dug);
        Assert.Empty(journey.Pack.Counts);
        Assert.Equal(Tile.Air, lands.At(next, spot.X)[spot.Row]);
        Assert.Equal(1, edits.CountIn(next));
        // And the real house never felt it.
        Assert.Equal(House.Squares().Count(), edits.CountIn(Any.Middle));
    }

    [Fact]
    public void Echoes_do_not_echo()
    {
        // One hole dug in an echo is not a building, so five clicks from the house there is still nothing.
        var (lands, _, _, x, floor) = Built();
        var next = Any.Middle.Turn(Dial.Grass, 1);
        for (var c = 0; c < 10; c++) lands.Change(next, x + 4 + c, floor, Tile.Air);
        Assert.Equal(0, LookAt(lands, Any.Middle.Turn(Dial.Grass, 5), x, floor).Changed);
    }

    [Fact]
    public void A_mine_and_a_few_steps_leave_no_echo()
    {
        var (edits, claims) = (new EditBook(), new ClaimBook());
        var lands = new Lands(Any.Wilds, edits, claims);
        for (var x = 100; x < 160; x++) for (var row = 420; row < 424; row++) lands.Change(Any.Middle, x, row, Tile.Air);
        for (var n = 0; n < Building.Fewest - 1; n++) lands.Change(Any.Middle, 200 + n, 300, Tile.Dirt);
        var next = Any.Middle.Turn(Dial.Grass, 1);
        Assert.All(Enumerable.Range(60, 200), x => Assert.True(lands.At(next, x).Raw.SequenceEqual(Any.Land.Raise(Any.Land.Survey(next), x).Raw)));
    }

    [Fact]
    public void Someone_next_door_sees_it_go_up_and_come_down()
    {
        var (lands, _, _, x, floor) = Built();
        var next = Any.Middle.Turn(Dial.Water, -1);
        Assert.True(LookAt(lands, next, x, floor).Wood > 0);
        foreach (var (c, r, _) in House.Squares()) lands.Change(Any.Middle, x + c, floor - House.Plan.Length + 1 + r, Tile.Air);
        Assert.Equal(0, LookAt(lands, next, x, floor).Changed);
    }

    [Fact]
    public void Everyone_sees_the_same_echo_whatever_order_things_happened_in()
    {
        var (lands, edits, _, x, _) = Built();
        var there = new EditBook();
        var shuffled = edits.In(Any.Middle).OrderBy(e => Noise.Hash(5, e.X, e.Row)).ToArray();
        foreach (var (ex, row, tile) in shuffled) there.Record(Any.Middle, ex, row, tile);
        var other = new Lands(Any.Wilds, there, new ClaimBook());
        for (var clicks = 0; clicks <= 5; clicks++)
        {
            var id = Any.Middle.Turn(Dial.Crags, -clicks);
            Assert.All(Enumerable.Range(x - Margin, House.Wide + 2 * Margin).Reverse(), c => Assert.True(other.At(id, c).Raw.SequenceEqual(lands.At(id, c).Raw)));
        }
    }

    [Fact]
    public void A_building_across_the_seam_of_the_world_is_one_building()
    {
        var (edits, claims) = (new EditBook(), new ClaimBook());
        var lands = new Lands(Any.Wilds, edits, claims);
        House.Build(lands, Any.Middle, Land.Width - 11);
        var found = Building.FindAll(edits.In(Any.Middle), Any.Middle, (id, x) => Any.Land.SurfaceRow(Any.Land.Survey(id), Land.Around(x)));
        Assert.Single(found);
        var next = Any.Middle.Turn(Dial.Grass, 1);
        Assert.Equal(House.Squares().Count(s => s.Tile == Tile.Wood), Enumerable.Range(-40, 80).Sum(x => Enumerable.Range(0, Column.Height).Count(r => lands.At(next, x)[r] == Tile.Wood)));
    }

    [Fact]
    public void Inside_a_house_is_indoors_and_outside_is_not()
    {
        var (lands, _, _, x, floor) = Built();
        Assert.True(lands.At(Any.Middle, x + 10).IsIndoors(floor - 2));
        Assert.True(lands.At(Any.Middle.Turn(Dial.Ore, 1), x + 10).IsIndoors(floor - 2));
        Assert.False(lands.At(Any.Middle, x - 3).IsIndoors(floor - 2));
        Assert.False(lands.At(Any.Middle, x + 10).IsIndoors(floor - 14));
    }

    /// <summary>The state is one thing: decay at home is the same ladder as an echo that many clicks further away.</summary>
    [Fact]
    public void Decay_at_home_and_echoes_use_the_same_decay_plus_distance()
    {
        var realm = Any.NewRealm();
        var lands = realm.Lands;
        var x = House.LevelGround(lands, Any.Middle);
        var floor = House.Build(lands, Any.Middle, x);
        var whole = House.Squares().Count(s => s.Tile == Tile.Wood);
        var ash = Any.Enter(realm, "ash");
        var next = Any.Middle.Turn(Dial.Grass, 1);
        Assert.Equal(whole, LookAt(lands, next, x, floor).Wood);

        Round();
        var built = Assert.Single(lands.BuildingsIn(Any.Middle));
        Assert.Equal((1, 1), (built.Decay, built.Stale));
        Assert.InRange(LookAt(lands, next, x, floor).Wood, 1, whole - 1);

        Round();
        Assert.Equal((2, 2), (built.Decay, built.Stale));
        var beside = LookAt(lands, next, x, floor);
        Assert.Equal(0, beside.Wood);
        Assert.True(beside.Roomy > 0);
        var further = LookAt(lands, Any.Middle.Turn(Dial.Grass, 2), x, floor);
        Assert.Equal((0, 0), (further.Wood, further.Roomy));
        Assert.True(further.Rise > 1.5);

        void Round()
        {
            realm.DarknessKept = new DarknessState(new BlightState(0, 0), 1e-9);
            realm.Step();
            Assert.True(realm.HurtHeart(5, "ash"));
        }
    }

    [Fact]
    public void A_keep_under_the_bottom_fold_does_not_hide_echoes_at_the_surface_above_it()
    {
        var keep = Any.Under(SiteKind.DemonFortress, 1)[0];
        var realm = Any.NewRealm(keep.Dimension, 0);
        var lands = realm.Lands;
        var next = keep.Dimension.Turn(Dial.Grass, 1);
        var floor = lands.At(next, keep.Middle).Surface;
        for (var c = -3; c <= 3; c++)
            for (var up = 1; up <= 4; up++) lands.Change(next, keep.Middle + c, floor - up, Tile.Wood);
        Assert.Contains(Enumerable.Range(keep.Middle - 10, 21), c => lands.At(keep.Dimension, c).Raw.Contains(Tile.Wood));
    }

    /// <summary>An edit at home reaches every echo at once, while the building is fresh and while it is decayed.</summary>
    [Fact]
    public void Editing_a_building_at_home_updates_every_echo_fresh_and_decayed()
    {
        var realm = Any.NewRealm();
        var lands = realm.Lands;
        var home = Any.Middle;
        var x = House.LevelGround(lands, home);
        var floor = House.Build(lands, home, x);
        var ash = Any.Enter(realm, "ash");
        ash.Journey.Curtain.Jump(home, x - 30);
        ash.Journey.Body.State = new BodyState(x - 29.5, lands.At(home, x - 30).Surface, 0, 0, true, 1);

        DimensionId Away(int clicks) => home.Turn(Dial.Grass, clicks);
        Tile[][] Shot(int clicks) => [.. Enumerable.Range(x - 28, House.Wide + 56).Select(c => lands.At(Away(clicks), c).Raw.Slice(floor - 28, 40).ToArray())];
        static int Changes(Tile[][] before, Tile[][] after) => Enumerable.Range(0, before.Length).Sum(c => Enumerable.Range(0, before[c].Length).Count(r => before[c][r] != after[c][r]));

        var fresh = Enumerable.Range(0, 6).Select(Shot).ToArray();
        // Add a stone tower with glass and a brick cap, right of the roof.
        for (var r = 0; r < 5; r++)
            for (var c = 15; c <= 16; c++)
                lands.Change(home, x + c, floor - 10 - r, r == 2 ? Tile.Glass : Tile.Stone);
        for (var c = 14; c <= 17; c++) lands.Change(home, x + c, floor - 15, Tile.Brick);
        var built = Enumerable.Range(0, 6).Select(Shot).ToArray();
        foreach (var clicks in Enumerable.Range(0, 5))
            Assert.True(Changes(fresh[clicks], built[clicks]) > 0, $"fresh echo {clicks} did not change");
        Assert.Equal(0, Changes(fresh[5], built[5]));
        // The nearest echo is the same building, so it has the same new bricks.
        Assert.Equal(4, Enumerable.Range(x - 28, House.Wide + 56).Sum(c => Enumerable.Range(floor - 28, 40).Count(r => lands.At(Away(1), c)[r] == Tile.Brick)));

        // One unvisited cycle leaves it worn at home, and every echo a step further down.
        Round();
        var worn = Assert.Single(lands.BuildingsIn(home));
        Assert.Equal((1, 1), (worn.Decay, worn.Stale));
        var decayed = Enumerable.Range(0, 6).Select(Shot).ToArray();
        var corner = worn.Corner;
        // Add a brick spire above the corner while it is decayed.
        lands.Change(home, corner.X + 1, corner.Row - 1, Tile.Brick);
        lands.Change(home, corner.X + 2, corner.Row - 1, Tile.Brick);
        lands.Change(home, corner.X + 1, corner.Row - 2, Tile.Brick);
        var edited = Assert.Single(lands.BuildingsIn(home));
        Assert.NotEqual(corner, edited.Corner);
        Assert.Equal((1, 1), (edited.Decay, edited.Stale));
        Assert.Single(realm.Edits.StatesIn(home));
        var rebuilt = Enumerable.Range(0, 6).Select(Shot).ToArray();
        foreach (var clicks in Enumerable.Range(0, 4))
            Assert.True(Changes(decayed[clicks], rebuilt[clicks]) > 0, $"decayed echo {clicks} did not change");
        Assert.Equal(0, Changes(decayed[4], rebuilt[4]));
        Assert.Equal(0, Changes(decayed[5], rebuilt[5]));

        void Round()
        {
            realm.DarknessKept = new DarknessState(new BlightState(Blight.Most - 1, Blight.Most - 1), 1e-9);
            realm.Step();
            Assert.True(realm.HurtHeart(5, "ash"));
            realm.DarknessKept = new DarknessState(new BlightState(0, 0), 1);
        }
    }

    [Fact]
    public void Whatever_shape_is_built_nothing_breaks() =>
        Gen.Select(Any.Id, Gen.Int[0, 100_000]).Sample((id, seed) =>
        {
            var random = new Random(seed);
            var lands = new Lands(Any.Wilds, new EditBook(), new ClaimBook());
            var x = random.Next(Land.Width);
            var ground = lands.At(id, x).Surface + random.Next(-30, 60);
            for (var n = 0; n < 12; n++)
            {
                var (left, top, wide, tall) = (x + random.Next(-20, 20), ground + random.Next(-15, 10), random.Next(1, 14), random.Next(1, 8));
                var tile = random.Next(3) == 0 ? Tile.Air : Tile.Wood;
                for (var c = 0; c < wide; c++) for (var r = 0; r < tall; r++) lands.Change(id, left + c, top + r, tile);
            }
            for (var clicks = 1; clicks <= 4; clicks++)
            {
                var there = Any.Click(id, Dial.Air) is var one && clicks == 1 ? one : id.Turn(Dial.Air, id[Dial.Air] < 8 ? clicks : -clicks);
                for (var c = x - 60; c < x + 60; c++)
                {
                    var column = lands.At(there, c);
                    Assert.Equal(Tile.Bedrock, column[Column.Height - 1]);
                    Assert.False(column[column.Surface - 1] is Tile.Turf or Tile.Bedrock);
                }
            }
        }, iter: 25);
}
