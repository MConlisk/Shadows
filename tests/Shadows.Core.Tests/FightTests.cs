using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Xunit.Abstractions;

namespace Shadows.Core.Tests;

public class FightTests(ITestOutputHelper output)
{
    [Fact]
    public void Someone_standing_still_is_found_by_beasts_that_were_never_seen_arriving()
    {
        var realm = Any.NewRealm();
        var t = Any.Enter(realm, "ash");
        var known = new HashSet<int>();
        var hurt = false;
        for (var n = 0; n < 60 * 120 && !hurt; n++)
        {
            realm.Act(t, new Intent());
            realm.Step();
            foreach (var beast in realm.Beasts)
                if (known.Add(beast.Id)) Assert.True(Math.Abs(beast.Body.X - t.Journey.Body.X) > Curtain.Reach, "it appeared in plain sight");
            hurt = t.Journey.Health < Character.UsualHealth;
        }
        output.WriteLine($"{known.Count} beasts came");
        Assert.True(hurt);
        Assert.InRange(realm.Beasts.Count(b => !b.Kind.IsSmall()), 1, 6);
    }

    [Fact]
    public void Beasts_keep_well_away_from_the_town_and_never_start_on_claimed_land()
    {
        var realm = new Realm(random: new Random(3));
        var t = Any.Enter(realm, "ash");
        var (town, came) = (realm.Town, false);
        realm.Claims.Place("birch", Town.Dimension, town.West - Town.Outskirts - 60, 300);
        for (var n = 0; n < 60 * 120; n++)
        {
            // Out of the gate and back in, leading them on.
            var goal = n / 1500 % 2 == 0 ? town.West - Town.Outskirts - 25 : town.West + 30;
            realm.Act(t, new Intent { Walk = Math.Clamp((float)(goal - t.Journey.Body.X), -1, 1), Run = true, Jump = t.Journey.Body.SpeedX == 0 && n % 30 < 14 });
            var before = realm.Beasts.Select(b => b.Id).ToHashSet();
            realm.Step();
            foreach (var beast in realm.Beasts)
            {
                // Nobody minds a mouse.
                if (beast.Kind.IsSmall()) continue;
                Assert.False(town.Keeps(beast.Dimension, beast.Body.Column), $"a {beast.Kind} is {beast.Body.Column - town.West + Town.Outskirts} squares too close");
                came = true;
                if (!before.Contains(beast.Id)) Assert.Null(realm.Claims.At(beast.Dimension, beast.Body.Column));
            }
        }
        Assert.True(came, "none came at all");
    }

    [Fact]
    public void Every_kind_of_beast_can_live_anywhere_without_ending_up_in_a_wall() =>
        Gen.Select(Any.Id, Gen.Int[0, 100_000]).Sample((id, seed) =>
        {
            var random = new Random(seed);
            var realm = new Realm(random: random) { Arrivals = (id, random.Next(Land.Width)) };
            var t = Any.Enter(realm, "ash");
            foreach (var kind in Enum.GetValues<BeastKind>()) realm.Loose(kind, id, t.Journey.Body.X + random.Next(-20, 20), t.Journey.Body.Feet - 3);
            for (var n = 0; n < 400; n++)
            {
                realm.Act(t, new Intent { Walk = random.Next(-1, 2) });
                realm.Step();
                foreach (var b in realm.Beasts.Where(b => !b.Nature.IsGhostly))
                    Assert.False(realm.Lands.At(b.Dimension, b.Body.Column)[(int)(b.Body.Feet - 0.5)].IsSolid(), $"a {b.Kind} is in a wall");
            }
        }, iter: 25);

    [Fact]
    public void A_slime_gets_about_by_hopping_and_a_snail_never_leaves_the_ground_to_do_it()
    {
        foreach (var (kind, hops) in new[] { (BeastKind.Slime, true), (BeastKind.Snail, false) })
        {
            var realm = Any.NewRealm();
            var t = Any.Enter(realm, "ash");
            // Too far off to be after anybody. What is hunting jumps, whatever it is.
            var beast = realm.Loose(kind, Any.Middle, t.Journey.Body.X + 42, realm.Lands.At(Any.Middle, t.Journey.Body.Column + 42).Surface - 1);
            var (ticks, aloft) = (0, 0);
            for (var n = 0; n < 60 * 12 && realm.Beasts.Any(b => b.Id == beast.Id); n++)
            {
                realm.Act(t, new Intent());
                realm.Step();
                // The first second goes on coming down to the ground.
                if (n < 60) continue;
                (ticks, aloft) = (ticks + 1, aloft + (beast.Body.Grounded ? 0 : 1));
            }
            output.WriteLine($"a {kind} was off the ground {aloft} ticks out of {ticks}");
            Assert.True(ticks > 300, "it was gone before there was anything to see");
            if (hops) Assert.True(aloft > ticks / 4);
            else Assert.True(aloft < ticks / 4);
        }
    }

    [Fact]
    public void Slimes_live_in_the_wet_and_below_ground_and_nowhere_else() =>
        Gen.Select(Any.Id, Gen.Enum<Biome>(), Gen.Int[0, 300]).Sample((id, biome, depth) =>
            Assert.Equal(depth >= Bestiary.Below || biome is Biome.Marsh or Biome.Glowcaps, Bestiary.LivingIn(id, biome, depth).Contains(BeastKind.Slime)));

    [Fact]
    public void Whoever_falls_lies_still_then_wakes_whole_in_the_town_or_at_their_stone()
    {
        foreach (var claimed in new[] { false, true })
        {
            var realm = Any.NewRealm();
            var t = Any.Enter(realm, "ash");
            var home = Any.Middle.Turn(Dial.Soil, 3);
            if (claimed) Assert.Equal(ClaimOutcome.Granted, realm.Claims.Place("ash", home, 900, realm.Lands.At(home, 900).Surface - 1));
            t.Journey.Pack.Add(Tile.Gold, 4);
            var told = new List<Notice>();
            realm.Told += (_, notice) => told.Add(notice);
            for (var n = 0; n < 60 * 60 && t.Journey.Fallen <= 0; n++)
            {
                if (n % 120 == 0) realm.Loose(BeastKind.Husk, Any.Middle, t.Journey.Body.X + 1, t.Journey.Body.Feet);
                realm.Act(t, new Intent());
                realm.Step();
            }
            Assert.Contains(told, n => n.Kind == NoticeKind.Fell && n.A == (int)BeastKind.Husk + 1);
            var x = t.Journey.Body.X;
            for (var n = 0; n < 60; n++) realm.Act(t, new Intent { Walk = 1 });
            Assert.InRange(t.Journey.Body.X, x - 6, x + 6);
            for (var n = 0; n < 60 * 4; n++) realm.Act(t, new Intent());
            Assert.Equal((0, Character.UsualHealth), (t.Journey.Fallen, t.Journey.Health));
            Assert.Equal(claimed ? home : Town.Dimension, t.Journey.Here);
            Assert.Equal(claimed ? 900 : realm.Town.Middle, t.Journey.Body.Column);
            Assert.True(t.Journey.Curtain.IsWhole);
            Assert.Equal(4, t.Journey.Pack[Tile.Gold]);
        }
    }

    [Fact]
    public void People_can_fight_but_not_through_shadow_or_walls_or_in_the_town()
    {
        Assert.True(Strikes(Any.Middle, wall: false) > 0);
        Assert.Equal(0, Strikes(Any.Middle.Turn(Dial.Grass, 1), wall: false));
        Assert.Equal(0, Strikes(Any.Middle, wall: true));

        var realm = new Realm();
        var (ash, birch) = (Any.Enter(realm, "ash"), Any.Enter(realm, "birch"));
        for (var n = 0; n < 200; n++) realm.Act(ash, new Intent { Strike = new Spot(birch.Journey.Body.Column, (int)birch.Journey.Body.Waist) });
        Assert.Equal(Character.UsualHealth, birch.Journey.Health);

        static double Strikes(DimensionId victimAt, bool wall)
        {
            var realm = Any.NewRealm();
            var ash = Any.Enter(realm, "ash");
            var birch = Any.Enter(realm, "birch");
            birch.Journey.Curtain.Jump(victimAt, 3);
            birch.Journey.Body.State = birch.Journey.Body.State with { X = 3.5 };
            if (wall) for (var row = 200; row < 500; row++) realm.Lands.Change(Any.Middle, 1, row, Tile.Stone);
            if (wall) ash.Journey.Body.State = ash.Journey.Body.State with { X = -0.5 };
            for (var n = 0; n < 30; n++) foreach (var t in realm.Here) realm.Act(t, new Intent());
            for (var n = 0; n < 20; n++) realm.Act(ash, new Intent { Strike = new Spot(birch.Journey.Body.Column, (int)birch.Journey.Body.Waist) });
            return Character.UsualHealth - birch.Journey.Health;
        }
    }

    [Fact]
    public void Names_are_cleaned_and_keys_decide_who_is_who()
    {
        Assert.Equal("Old Rowan", Realm.CleanName("  Old   Rowan\n"));
        Assert.Null(Realm.CleanName(" \t<>"));
        Assert.Equal(16, Realm.CleanName(new string('x', 99))!.Length);

        var realm = Any.NewRealm();
        var ash = Any.Enter(realm, "ash");
        realm.Claims.Place("ash", Any.Middle, 9, 300);
        Assert.Equal(Entry.AlreadyHere, realm.Join("key of ash", "someone", out _));
        realm.Leave(ash);
        Assert.Equal(Entry.NameTaken, realm.Join("a thief", "ASH", out _));
        // Nobody keeps a name by only looking in, or takes one that holds land here.
        realm.Leave(Any.Enter(realm, "Hazel"));
        Assert.Equal(Entry.Welcome, realm.Join("someone else", "hazel", out _));
        realm.Claims.Place("Alder", Any.Middle, 1200, 300);
        Assert.Equal(Entry.NameTaken, realm.Join("a thief", "alder", out _));
        // The same person under a new name still holds their land.
        Assert.Equal(Entry.Welcome, realm.Join("key of ash", "Aspen", out var aspen));
        Assert.Equal("Aspen", realm.Claims.At(Any.Middle, 9)!.Claims[0].Holder);
        Assert.Equal(0, aspen!.Journey.Has(Tile.ClaimStone));
        Assert.Equal(Entry.Welcome, realm.Join("a thief", "ash", out _));
        Assert.Null(realm.Claims.Of("ash"));
    }

    [Fact]
    public void Lamps_hang_in_the_open_and_can_be_walked_through()
    {
        var (journey, _, _, _) = Any.NewJourney();
        for (var n = 0; n < 60; n++) journey.Step(new Intent(), 1 / 60.0);
        var spot = Enumerable.Range(-1, 3).Select(off => new Spot(journey.Body.Column + off, journey.ColumnAt(journey.Body.Column + off).Surface - 1))
            .First(s => journey.TileAt(s.X, s.Row) == Tile.Air && journey.Body.Covers(s));
        Assert.False(journey.CanPlace(spot, Tile.Lamp));
        journey.Pack.Add(Tile.Lamp);
        Assert.True(journey.CanPlace(spot, Tile.Lamp));
        journey.Step(new Intent { Place = spot, Holding = Tile.Lamp }, 1 / 60.0);
        Assert.Equal(Tile.Lamp, journey.TileAt(spot.X, spot.Row));
        var feet = journey.Body.Feet;
        journey.Step(new Intent(), 1 / 60.0);
        Assert.Equal(feet, journey.Body.Feet);
    }
}
