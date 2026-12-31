using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Xunit.Abstractions;

namespace Shadows.Core.Tests;

/// <summary>What the corruption does to a ruin once it has it, and to the ore in the ground.</summary>
public class HauntTests(ITestOutputHelper output)
{
    private static readonly Site[] Ruins = Gather();

    private static Site[] Gather()
    {
        var sites = new Sites(Any.Land);
        var found = new List<Site>();
        foreach (var kind in Enum.GetValues<SiteKind>().Where(k => k != SiteKind.Hold))
        {
            if (kind is SiteKind.DemonFortress or SiteKind.KingdomOfChaos or SiteKind.ThroneOfDarkness)
            {
                found.AddRange(Any.Under(kind, 1, (int)kind));
                continue;
            }
            found.AddRange(Enumerable.Range(0, 2).Select(n => sites.Somewhere(Town.Dimension, 8, 20, s => s.Kind == kind, 40 + n)).OfType<Site>());
        }
        return [.. found.DistinctBy(s => s.Key)];
    }

    /// <summary>Somebody outside a ruin, with as little of the corruption about as it takes for that to have the ruin.</summary>
    private static (Realm Realm, Traveller Ash, List<Notice> Told) Beside(Site ruin, bool isCorrupted = true)
    {
        var realm = new Realm(random: new Random(7)) { Arrivals = (ruin.Dimension, ruin.First - 30), ArrivalRow = ruin.IsUnder ? ruin.Level : null };
        for (var reach = 0; isCorrupted && !realm.Lands.HasGone(ruin); reach++) realm.Lands.Blight.Reach = reach;
        var ash = Any.Enter(realm, "ash");
        var told = new List<Notice>();
        realm.Told += (_, notice) => told.Add(notice);
        return (realm, ash, told);
    }

    /// <param name="isSafe">Nothing that hurts them matters.</param>
    private static void Run(Realm realm, Traveller who, double seconds, Action? each = null, bool isSafe = true)
    {
        for (var n = 0; n < seconds * 60; n++)
        {
            realm.Act(who, new Intent());
            realm.Step();
            if (isSafe) who.Journey.Correct(who.Journey.Character.FullHealth, 0);
            each?.Invoke();
        }
    }

    private static Beast[] Dead(Realm realm) => [.. realm.Beasts.Where(b => b.Kind.IsUndead())];

    [Fact]
    public void Nobody_is_in_a_ruin_until_the_corruption_has_it_and_then_it_is_guarded_from_top_to_bottom()
    {
        Assert.Equal(Enum.GetValues<SiteKind>().Count(k => k != SiteKind.Hold), Ruins.Select(r => r.Kind).Distinct().Count());
        foreach (var ruin in Ruins)
        {
            var (quiet, _, _) = Beside(ruin, isCorrupted: false);
            Run(quiet, quiet.Here[0], 1.5);
            // Some deep keeps are so near the darkness that it has them from the start.
            if (!quiet.Lands.HasGone(ruin)) Assert.Empty(Dead(quiet));

            var (realm, ash, _) = Beside(ruin);
            Run(realm, ash, 0.6);
            var dead = Dead(realm);
            output.WriteLine($"{ruin.Kind}: {dead.Count(d => d.Kind == BeastKind.Skeleton)} skeletons and {dead.Count(d => d.Kind == BeastKind.Ghast)} ghasts, corrupted at {realm.Lands.Blight.Reach}");
            // Nobody is up yet at the other end of a mine.
            Assert.Equal(ruin.Posts.Count(p => Math.Abs(Land.Between(p.At.X, ash.Journey.Body.X)) < 130), dead.Length);
            Assert.Contains(dead, d => d.Kind == BeastKind.Skeleton);
            Assert.Contains(dead, d => d.Kind == BeastKind.Ghast);
            Assert.Contains(ruin.Posts, p => p.Post == Post.Ghast);
            foreach (var one in dead) Assert.Contains(ruin.Posts, p => (p.Post == Post.Ghast) == (one.Kind == BeastKind.Ghast) && Math.Abs(Land.Between(p.At.X + 0.5, one.Body.X)) < 2.5 && Math.Abs(p.At.Row + 1 - one.Body.Feet) < 3.5);
            // One of them is beside the best there is to be had there.
            var best = ruin.Chests.MaxBy(c => c.Worth).At;
            Assert.Contains(ruin.Posts, p => Math.Abs(p.At.X - best.X) <= 8 && Math.Abs(p.At.Row - best.Row) <= 4);
        }
        Assert.True(Ruins.Where(r => r.Kind == SiteKind.Fortress).Min(r => r.Posts.Count) > Ruins.Where(r => r.Kind == SiteKind.Fountain).Max(r => r.Posts.Count));
    }

    [Fact]
    public void A_keep_under_the_bottom_fold_does_not_wake_for_somebody_on_the_surface_above_it()
    {
        var ruin = Any.Under(SiteKind.DemonFortress, 1)[0];
        var above = new Realm(random: new Random(7)) { Arrivals = (ruin.Dimension, ruin.First - 30) };
        for (var reach = 0; !above.Lands.HasGone(ruin); reach++) above.Lands.Blight.Reach = reach;
        var top = Any.Enter(above, "ash");
        Run(above, top, 0.6);
        Assert.Empty(Dead(above));

        var deep = new Realm(random: new Random(7)) { Arrivals = (ruin.Dimension, ruin.First - 30), ArrivalRow = ruin.Level };
        for (var reach = 0; !deep.Lands.HasGone(ruin); reach++) deep.Lands.Blight.Reach = reach;
        var low = Any.Enter(deep, "ash");
        Run(deep, low, 0.6);
        Assert.NotEmpty(Dead(deep));
    }

    [Fact]
    public void Whoever_goes_in_has_them_to_deal_with()
    {
        foreach (var ruin in Ruins.DistinctBy(r => r.Kind))
        {
            var (realm, ash, _) = Beside(ruin);
            Any.School(ash.Journey.Character, CharacterClass.Warden, (AttributeKind.Toughness, 10));
            var post = ruin.Posts.First(p => p.Post == Post.Skeleton).At;
            ash.Journey.Curtain.Jump(ruin.Dimension, post.X);
            ash.Journey.Body.State = new BodyState(post.X + 0.5, post.Row + 1, 0, 0, true, 1);
            // The land itself does them harm too, but only a little at a time.
            var (hits, full) = (0, ash.Journey.Character.FullHealth);
            Run(realm, ash, 20, () =>
            {
                hits += ash.Journey.Health < full - 4 ? 1 : 0;
                ash.Journey.Correct(full, 0);
            }, isSafe: false);
            output.WriteLine($"{ruin.Kind}: struck {hits} times in 20 seconds");
            Assert.InRange(hits, 4, 60);
        }
    }

    [Fact]
    public void Whoever_is_brought_down_stays_down_and_after_the_last_of_them_it_is_quiet()
    {
        var ruin = Ruins.First(r => r.Kind == SiteKind.Watchtower);
        var (realm, ash, told) = Beside(ruin);
        Run(realm, ash, 0.6);
        var all = Dead(realm).Length;
        realm.Wound(Dead(realm)[0], 1e6, "ash");
        Leave();
        Assert.Equal(all - 1, Dead(realm).Length);
        Assert.DoesNotContain(told, n => n.Kind == NoticeKind.RuinQuiet);

        // However long that is, and whatever becomes of the world in the meantime.
        using var save = new MemoryStream();
        SavedRealm.Write(save, realm);
        var back = SavedRealm.Read(new MemoryStream(save.ToArray()));
        Assert.Single(Enumerable.Range(0, ruin.Posts.Count), n => back.Lands.Sites.IsSlain(ruin, n));

        foreach (var one in Dead(realm)) realm.Wound(one, 1e6, "ash");
        Assert.Single(told, n => n.Kind == NoticeKind.RuinQuiet);
        Leave();
        Assert.Empty(Dead(realm));

        void Leave()
        {
            Run(realm, ash, 5, () => ash.Journey.Body.State = new BodyState(ruin.First - 700, 60, 0, 0, true, 1));
            Assert.Empty(Dead(realm));
            ash.Journey.Body.State = ash.Journey.Body.State with { X = ruin.First - 30 };
            Run(realm, ash, 1);
        }
    }

    [Fact]
    public void They_never_go_far_from_where_they_belong()
    {
        var ruin = Ruins.First(r => r.Kind == SiteKind.Shrine);
        var (realm, ash, _) = Beside(ruin);
        Run(realm, ash, 0.6);
        // They have been hurt, so they are after somebody, who goes further and further off.
        foreach (var one in Dead(realm)) realm.Wound(one, 1, "ash");
        var way = -30.0;
        Run(realm, ash, 25, () =>
        {
            way = Math.Max(-80, way - 4 / 60.0);
            var x = ruin.First + way;
            ash.Journey.Body.State = new BodyState(x, realm.Lands.At(ruin.Dimension, (int)Math.Floor(x)).Surface, 0, 0, true, 1);
            foreach (var one in Dead(realm)) Assert.True(ruin.IsNear(one.Body.Column, 45), $"a {one.Kind} is {Land.Between(ruin.First, one.Body.X)} from there");
        });
    }

    [Fact]
    public void No_wall_is_anything_to_a_ghast_and_cold_fire_only_goes_where_there_is_none()
    {
        var room = new Room();
        room.Stand(room.Ash, 15);
        var ghast = room.Realm.Loose(BeastKind.Ghast, Any.Middle, room.West - 8, room.Floor);
        Assert.True(room.Lands.At(Any.Middle, (int)ghast.Body.X)[(int)ghast.Body.Waist].IsSolid());
        var (hasFlown, isIn) = (false, false);
        Run(room.Realm, room.Ash, 15, () =>
        {
            isIn |= ghast.Body.X > room.West + 1;
            foreach (var fire in room.Realm.FlightsAround(room.Ash).Where(f => f.Kind == MissileKind.ColdFire))
            {
                hasFlown = true;
                Assert.False(room.Lands.At(Any.Middle, (int)Math.Floor(fire.X))[(int)Math.Floor(fire.Row)].IsSolid(), "there was fire in a wall");
            }
        });
        Assert.True(isIn && hasFlown);
        // It can be brought down like anything else.
        room.Realm.Wound(ghast, 1e6, "ash");
        room.Realm.Step();
        Assert.DoesNotContain(ghast, room.Realm.Beasts);
    }

    [Fact]
    public void Ore_turns_wherever_the_corruption_has_that_and_nothing_else_does()
    {
        var (_, _, _, lands) = Any.NewJourney();
        int[] some = [.. Enumerable.Range(0, 120).Select(n => 300 + 17 * n)];
        var was = some.Select(Of).ToArray();
        var found = was.Sum(c => c.Count(t => t.IsOre()));
        Assert.True(found > 200);
        Assert.DoesNotContain(was, c => c.Contains(Tile.Umbrite));
        // Something that somebody put there is no part of the land.
        var row = lands.At(Any.Middle, some[0]).Surface - 1;
        lands.Change(Any.Middle, some[0], row, Tile.Gold);

        var before = 0;
        for (var reach = 0; reach <= Blight.Most - 1; reach += 5)
        {
            lands.Blight.Reach = reach;
            var turned = 0;
            foreach (var (x, column) in some.Zip(was))
            {
                var (now, isGone) = (Of(x), lands.Blight.Has(Any.Middle, Dial.Ore, x));
                for (var r = 0; r < Column.Height; r++) if (r != row || x != some[0]) Assert.Equal(isGone && column[r].IsOre() ? Tile.Umbrite : column[r], now[r]);
                turned += isGone ? 1 : 0;
            }
            Assert.Equal(Tile.Gold, lands.At(Any.Middle, some[0])[row]);
            Assert.True(turned >= before);
            before = turned;
        }
        Assert.Equal(some.Length, before);
        // It all goes back to what it was once the darkness is beaten.
        lands.Blight.Reach = Blight.Cleared;
        Assert.Equal(was[1..], some[1..].Select(Of));

        Tile[] Of(int x) => lands.At(Any.Middle, x).Raw.ToArray();
    }

    /// <summary>The mine asks what is in a square of it without having the whole of the column made. It had better get the same answer.</summary>
    [Fact]
    public void What_is_in_a_square_of_a_ruin_is_the_same_however_it_is_asked_for()
    {
        var mine = Ruins.First(r => r.Kind == SiteKind.Mine);
        foreach (var isCorrupted in new[] { false, true })
        {
            var (realm, _, _) = Beside(mine, isCorrupted);
            if (isCorrupted) realm.Lands.Blight.Reach = Blight.Most - 1;
            var ore = 0;
            for (var x = mine.First; x < mine.First + mine.Wide; x += 3)
                for (var row = mine.Level; row < Math.Min(Column.Height - 8, mine.Level + 140); row++)
                    if (realm.Lands.InSite(mine.Dimension, new Spot(x, row)) is { } tile)
                    {
                        Assert.Equal(realm.Lands.At(mine.Dimension, x)[row], tile);
                        if (tile.IsOre()) Assert.Equal(isCorrupted, tile == Tile.Umbrite);
                        ore += tile.IsOre() ? 1 : 0;
                    }
            Assert.True(ore > 20);
        }
    }

    [Fact]
    public void What_comes_of_corrupted_ore_is_the_best_there_is_and_takes_more_than_metal_to_make()
    {
        Assert.Equal((Gear.Pick, Grade.Crystal), Tools.For(Tile.Umbrite));
        var made = Craft.All.Where(r => r.Makes.AsGear is var (_, grade) && grade is Grade.Umbrite or Grade.EnhancedUmbrite).ToArray();
        Assert.Equal(16, made.Length);
        Assert.All(made.Where(r => r.Makes.AsGear!.Value.Grade == Grade.Umbrite), r => Assert.Contains(r.Needs, n => n.Item == Tile.Umbrite));
        // Wood won't hold it. Only skeletons leave bone, and they are only where the corruption is.
        Assert.All(made.Where(r => r.Makes.AsGear is var (gear, grade) && grade == Grade.Umbrite && gear is Gear.Pick or Gear.Axe or Gear.Shovel or Gear.Sword or Gear.Spear), r => Assert.Contains(r.Needs, n => n.Item == Good.Bone));
        Assert.Equal([BeastKind.Skeleton], Enum.GetValues<BeastKind>().Where(k => Bestiary.Of(k).Leaves.What == Good.Bone && Bestiary.Of(k).Leaves.Count > 0));
        foreach (var other in Enum.GetValues<Grade>().Where(g => g < Grade.Umbrite)) Assert.True(other.Making().Harm < Grade.Umbrite.Making().Harm && other.Making().Speed < Grade.Umbrite.Making().Speed && other.Making().Armor < Grade.Umbrite.Making().Armor);
    }
}
