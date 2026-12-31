using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Xunit.Abstractions;

namespace Shadows.Core.Tests;

/// <summary>Where ruins and holds are, how they are built, and who gets into them which way.</summary>
public class SiteTests(ITestOutputHelper output)
{
    private const double Tick = 1 / 60.0;
    /// <summary>How high anyone can jump, and how far they can reach with their arms.</summary>
    private const int Leap = 4;

    /// <summary>A few of every kind, each somewhere else. The deep ones are looked for under the bottom fold.</summary>
    private static readonly Site[] Some = Gather();

    private static Site[] Gather()
    {
        var sites = new Sites(Any.Land);
        var found = new List<Site>();
        foreach (var kind in Enum.GetValues<SiteKind>())
        {
            if (kind is SiteKind.DemonFortress or SiteKind.KingdomOfChaos or SiteKind.ThroneOfDarkness)
            {
                found.AddRange(Any.Under(kind, kind == SiteKind.DemonFortress ? 4 : 1, (int)kind));
                continue;
            }
            for (var n = 0; n < 6; n++)
                if (sites.Somewhere(Town.Dimension, 6 + 4 * n, 12 + 8 * n, s => s.Kind == kind, 100 * n + (int)kind) is { } site) found.Add(site);
        }
        return [.. found.DistinctBy(s => s.Key)];
    }

    public static TheoryData<SiteKind> Kinds => [.. Enum.GetValues<SiteKind>()];

    private static Lands Fresh() => new(Any.Land, new EditBook(), new ClaimBook());

    [Fact]
    public void There_are_some_of_every_kind_and_they_are_the_same_for_everybody()
    {
        Assert.All(Enum.GetValues<SiteKind>(), kind => Assert.True(Some.Count(s => s.Kind == kind) >= (kind is SiteKind.KingdomOfChaos or SiteKind.ThroneOfDarkness ? 1 : 4), $"there are only {Some.Count(s => s.Kind == kind)} of {kind}"));
        foreach (var site in Some)
        {
            var again = new Sites(new Land(Any.Land.Seed)).In(site.Dimension).Single(s => s.First == site.First);
            Assert.Equal((site.Kind, site.Level, site.Door), (again.Kind, again.Level, again.Door));
            Assert.Equal(site.Chests, again.Chests);
            Assert.Equal(site.Posts, again.Posts);
            Assert.Equal(site.Traps, again.Traps);
            Assert.Equal(site.Track, again.Track);
        }
        Assert.NotEqual(Around(new Sites(Any.Land)), Around(new Sites(new Land(99))));

        static (DimensionId, int)[] Around(Sites sites) => [.. Sites.Beside(Any.Middle).SelectMany(sites.In).Select(s => s.Key)];
    }

    [Fact]
    public void There_is_something_to_find_in_most_dimensions_and_nothing_much_to_fear_near_the_town()
    {
        var sites = new Sites(Any.Land);
        var random = new Random(5);
        foreach (var far in new[] { 0, 2, 8, 20, 50 })
        {
            var found = Enumerable.Range(0, 250).Select(_ => sites.In(Away(random, far))).ToArray();
            output.WriteLine($"{far,2} away: {found.Average(f => f.Count):0.00} in each, none in {found.Count(f => f.Count == 0) / 2.5:0}%, a hold in {found.Count(f => f.Any(s => s.IsHold)) / 2.5:0}%");
            if (far >= 8) Assert.InRange(found.Average(f => f.Count), 0.7, 2.5);
        }
        Gen.Select(Gen.Int[0, 11].Array[0, Sites.Peaceful - 1], Gen.Bool.Array[Sites.Peaceful]).Sample((dials, ways) =>
        {
            var id = dials.Zip(ways).Aggregate(Town.Dimension, (at, turn) => at.Turn((Dial)turn.First, turn.Second ? 1 : -1));
            Assert.DoesNotContain(new Sites(Any.Land).In(id), s => s.IsHold);
        }, iter: 300);
        // And the darkness has left nothing standing above the bottom fold beside it.
        Assert.All(Sites.Beside(DimensionId.Bottom), id => Assert.All(sites.In(id), s => Assert.True(s.IsUnder, $"a {s.Kind} stands above the bottom fold beside the darkness")));
        Assert.All(sites.In(Town.Dimension), s => Assert.False(Any.Land.Town.IsNear(s.Middle, s.Wide / 2 + 40)));
    }

    private static DimensionId Away(Random random, int clicks) => Enumerable.Range(0, clicks).Aggregate(Town.Dimension, (id, _) => id.Turn((Dial)random.Next(DimensionId.Dials), random.Next(2) * 2 - 1));

    [Fact]
    public void The_deep_places_are_under_the_bottom_fold_and_the_great_ones_only_where_the_darkness_is()
    {
        var sites = new Sites(Any.Land);
        var bottom = sites.In(DimensionId.Bottom);
        Assert.Contains(bottom, s => s.Kind == SiteKind.KingdomOfChaos);
        Assert.Contains(bottom, s => s.Kind == SiteKind.ThroneOfDarkness);
        Assert.All(bottom, s => Assert.True(s.IsUnder && s.IsDeep && s.Level >= Folds.Bottom, $"a {s.Kind} is not a deep place under the bottom fold"));
        Assert.Equal(bottom.Count, bottom.Select(s => s.First / 512).Distinct().Count());
        var random = new Random(19);
        for (var n = 0; n < 20; n++)
        {
            var id = n == 0 ? DimensionId.Bottom : Away(random, 1 + random.Next(40));
            var here = sites.In(id);
            Assert.DoesNotContain(here, s => (s.Kind is SiteKind.KingdomOfChaos or SiteKind.ThroneOfDarkness) && id != DimensionId.Bottom);
            Assert.All(here, s => Assert.Equal(s.IsUnder, s.Level >= Folds.Bottom));
        }
        Assert.NotEmpty(Any.Under(SiteKind.DemonFortress, 1));
    }

    [Fact]
    public void A_keep_under_the_bottom_fold_is_only_near_at_its_own_depth()
    {
        var lands = Fresh();
        foreach (var site in Some.Where(s => s.IsUnder))
        {
            var surface = new Land(Any.Land.Seed).Raise(Any.Land.Survey(site.Dimension), site.Middle).Surface;
            Assert.True(site.IsAtDepth(site.Level));
            Assert.True(site.IsNear(site.Middle, site.Level, 90));
            Assert.False(site.IsAtDepth(surface));
            Assert.False(site.IsNear(site.Middle, surface, 90));
            Assert.Null(lands.Sites.Bars(site.Dimension, site.Middle, surface));
            Assert.NotNull(lands.Sites.Bars(site.Dimension, site.Middle, site.Level - 1));
        }
    }

    [Fact]
    public void A_keep_under_the_bottom_fold_leaves_the_land_above_it_as_it_was()
    {
        var lands = Fresh();
        foreach (var site in Some.Where(s => s.IsUnder))
        {
            var natural = new Land(Any.Land.Seed).Raise(Any.Land.Survey(site.Dimension), site.Middle);
            var column = lands.At(site.Dimension, site.Middle);
            Assert.Equal(natural.Surface, column.Surface);
            for (var row = 0; row < Folds.Bottom; row++)
                if (!natural[row].IsOre()) Assert.Equal(natural[row], column[row]);
        }
    }

    [Fact]
    public void Some_parts_of_shadow_belong_to_bandits_and_most_do_not()
    {
        var sites = new Sites(Any.Land);
        var random = new Random(11);
        var shares = Enumerable.Range(0, 60).Select(_ => Away(random, 40)).Select(id => Sites.Beside(id).Count(b => sites.In(b).Any(s => s.IsHold))).ToArray();
        output.WriteLine($"holds within a click: {string.Join(' ', shares.Order())}");
        Assert.Contains(shares, n => n == 0);
        Assert.Contains(shares, n => n >= 3);
    }

    /// <summary>
    /// From inside, every way out but the door and the sky is through something nobody can break. A hold is somebody's home, and
    /// is built like anyone else's.
    /// </summary>
    [Fact]
    public void Nobody_can_dig_their_way_into_a_ruin()
    {
        var lands = Fresh();
        foreach (var site in Some.Where(s => !s.IsHold))
        {
            // Everything that can be got to by digging, from the ground beside it, without going in by the door or from above.
            var (west, wide, top, bottom) = (site.First - 6, site.Wide + 12, site.Level + 1, Math.Min(Column.Height - 8, site.Level + 150));
            var columns = Enumerable.Range(west, wide).Select(x => lands.At(site.Dimension, x)).ToArray();
            var reached = new bool[wide, bottom - top];
            var next = new Queue<(int C, int R)>();
            for (var r = 0; r < bottom - top; r++) foreach (var c in new[] { 0, wide - 1 }) Go(c, r);
            while (next.TryDequeue(out var at))
            {
                Assert.False(site.IsInside(new Spot(Land.Around(west + at.C), top + at.R)), $"{site.Kind} in {site.Dimension} can be dug into at {at.C}, {at.R}");
                Go(at.C - 1, at.R);
                Go(at.C + 1, at.R);
                Go(at.C, at.R - 1);
                Go(at.C, at.R + 1);
            }

            void Go(int c, int r)
            {
                if (c < 0 || c >= wide || r < 0 || r >= bottom - top || reached[c, r] || columns[c][top + r] is Tile.OldStone or Tile.Bedrock || columns[c][top + r].IsTrap()) return;
                reached[c, r] = true;
                next.Enqueue((c, r));
            }
        }
        Assert.Null(Tile.OldStone.DigTime());
        Assert.False(((Item)Tile.OldStone).AsTile!.Value.IsPlaceable());
    }

    /// <summary>
    /// Goes everywhere there is to go in a site, on foot, by jumping and by ladder, and breaks nothing. Then makes sure that there is
    /// a way back out from all of it.
    /// </summary>
    [Fact]
    public void Everything_in_one_can_be_got_to_from_the_door_and_got_back_out_of()
    {
        var lands = Fresh();
        foreach (var site in Some)
        {
            var (west, wide, top, bottom) = (site.First - 4, site.Wide + 8, site.Level - 45, Math.Min(Column.Height - 8, site.Level + 150));
            var tiles = new Tile[wide, bottom - top];
            for (var c = 0; c < wide; c++) for (var (r, column) = (0, lands.At(site.Dimension, west + c)); r < bottom - top; r++) tiles[c, r] = column[top + r];
            var door = (C: Land.Around(site.Door - west), F: site.Level - top);
            while (!Fits(door.C, door.F)) door.F--;
            var leads = new Dictionary<(int C, int F), List<(int C, int F)>>();
            var from = new Dictionary<(int C, int F), List<(int C, int F)>>();
            var next = new Queue<(int C, int F)>([door]);
            leads[door] = [];
            while (next.TryDequeue(out var at))
                foreach (var to in Ways(at.C, at.F))
                {
                    if (!from.TryGetValue(to, out var back)) from[to] = back = [];
                    back.Add(at);
                    if (!leads.TryAdd(to, [])) continue;
                    next.Enqueue(to);
                }

            foreach (var (chest, _) in site.Chests)
                Assert.True(leads.Keys.Any(k => Math.Abs(Land.Around(chest.X - west) - k.C) <= 3 && Math.Abs(chest.Row - top - k.F) <= 4), $"nobody can get to the chest at {Land.Around(chest.X - site.First)}, {chest.Row - site.Level} of the {site.Kind} in {site.Dimension}");
            foreach (var (post, who) in site.Posts)
                Assert.True(leads.ContainsKey((Land.Around(post.X - west), post.Row - top + 1)), $"nobody can stand where the {who} is at {Land.Around(post.X - site.First)}, {post.Row - site.Level} of the {site.Kind} in {site.Dimension}");

            var isOut = new HashSet<(int, int)> { door };
            next = new Queue<(int C, int F)>([door]);
            while (next.TryDequeue(out var at)) foreach (var back in from.GetValueOrDefault(at, [])) if (isOut.Add(back)) next.Enqueue(back);
            var stuck = leads.Keys.Where(k => !isOut.Contains(k) && site[new Spot(Land.Around(west + k.C), top + k.F - 1)] is not null).ToArray();
            Assert.True(stuck.Length == 0, stuck.Length == 0 ? "" : $"whoever gets to {stuck[0].C - 4}, {stuck[0].F + top - site.Level} of the {site.Kind} in {site.Dimension} is there for good");

            Tile At(int c, int r) => c < 0 || c >= wide || r < 0 || r >= bottom - top ? Tile.Bedrock : tiles[c, r];
            // Somebody is two squares across at the most, but only one on a ladder.
            bool IsClear(int c, int f) => !At(c, f - 1).IsSolid() && !At(c, f - 2).IsSolid() && !At(c, f - 3).IsSolid();
            bool HasLadder(int c, int f) => At(c, f - 1) == Tile.Ladder || At(c, f - 2) == Tile.Ladder || At(c, f - 3) == Tile.Ladder;
            bool Fits(int c, int f) => IsClear(c, f) && (HasLadder(c, f) || IsClear(c - 1, f) || IsClear(c + 1, f));
            bool IsHeld(int c, int f) => At(c, f).IsSolid() || HasLadder(c, f) || At(c, f) == Tile.Ladder || At(c, f - 1) == Tile.Water || !Fits(c, f + 1);

            IEnumerable<(int C, int F)> Ways(int c, int f)
            {
                if (!IsHeld(c, f))
                {
                    if (Fits(c, f + 1)) yield return (c, f + 1);
                    // In the air there is still some choosing where to come down.
                    foreach (var side in new[] { -1, 1 }) if (Fits(c + side, f + 1)) yield return (c + side, f + 1);
                    yield break;
                }
                if (At(c, f) == Tile.Ladder || HasLadder(c, f) && !At(c, f).IsSolid()) if (Fits(c, f + 1)) yield return (c, f + 1);
                if (HasLadder(c, f) && Fits(c, f - 1)) yield return (c, f - 1);
                for (var up = 0; up <= Leap && Fits(c, f - up); up++) foreach (var side in new[] { -1, 1 }) if (Fits(c + side, f - up)) yield return (c + side, f - up);
            }
        }
    }

    /// <summary>Walls that nobody can break would be in the way of anyone who is only passing.</summary>
    [Theory, MemberData(nameof(Kinds))]
    public void There_is_a_way_past_every_one_from_either_side(SiteKind kind)
    {
        foreach (var site in Some.Where(s => s.Kind == kind))
            foreach (var way in new[] { -1, 1 })
            {
                var lands = Fresh();
                var (from, to) = way > 0 ? (site.First, site.First + site.Wide - 1) : (site.First + site.Wide - 1, site.First);
                var body = new Body(from + 0.5, site.IsUnder ? site.Level : lands.GroundAt(site.Dimension, from));
                body.LiftClear(TileAt);
                var (ticks, stuck) = (0, 0);
                while ((body.X - to) * way < 0)
                {
                    Assert.True(++ticks < 60 * 60, $"stuck at {body.X - site.First:0.0}, {body.Feet - site.Level:0.0} of the {kind} in {site.Dimension}, going {(way > 0 ? "east" : "west")}");
                    var was = body.X;
                    // Up the ladder of a mine at once, or it leads down it.
                    var isAtShed = kind == SiteKind.Mine && Math.Abs(body.X - site.Door - 0.5) < 0.9 && body.Feet > site.Level - 10 && Land.Between(site.Door, site.Middle) * way > 0;
                    body.Step(TileAt, isAtShed ? 0 : way, false, isAtShed || stuck > 1 || body.SpeedY < 0, Tick);
                    stuck = Math.Abs(body.X - was) < 0.02 ? stuck + 1 : 0;
                }

                Tile TileAt(int x, int row) => lands.At(site.Dimension, x)[row];
            }
    }

    [Fact]
    public void Shadow_never_opens_inside_one()
    {
        var realm = Any.NewRealm();
        // Somewhere with all twelve ways to go from it, and walking up and down in front of it, over it and away again.
        foreach (var site in Some.Where(s => s.Kind is SiteKind.Fountain or SiteKind.Shrine or SiteKind.Hold).Take(9))
            foreach (var dial in new[] { Dial.Light, Dial.Hills, Dial.Grass })
            {
                var random = new Random(site.First + (int)dial);
                var (curtain, at) = (new Curtain(site.Dimension.Turn(dial, 2), site.First - 30, realm.Claims), site.First - 30);
                for (var n = 0; n < 60; n++)
                {
                    var (way, steps) = (random.Next(3) == 0 ? -1 : 1, random.Next(5, 50));
                    for (var s = 0; s < steps; s++)
                    {
                        var before = curtain.At(at);
                        curtain.Follow(at += way, dial);
                        var here = curtain.At(at);
                        if (here == before || realm.Lands.Sites.At(here, at) is not { } inside) continue;
                        // They have only just come to its edge.
                        Assert.True(Land.Around(at - inside.First) == (way > 0 ? 0 : inside.Wide - 1), $"walked into the middle of the {inside.Kind} in {inside.Dimension}");
                    }
                    // Nor can anyone see it with only a part of it there.
                    for (var x = at - Curtain.Reach + 1; x <= at + Curtain.Reach; x++)
                        if (curtain.At(x) != curtain.At(x - 1))
                            foreach (var id in new[] { curtain.At(x), curtain.At(x - 1) })
                                Assert.False(realm.Lands.Sites.At(id, x) is { } cut && cut == realm.Lands.Sites.At(id, x - 1), $"shadow cut through a site in {id} at {x}");
                }
            }
    }

    [Fact]
    public void Nobody_can_claim_a_ruin_or_land_that_bandits_have()
    {
        foreach (var site in Some)
        {
            var realm = Any.NewRealm();
            var said = site.IsHold ? ClaimOutcome.Lawless : ClaimOutcome.Ruined;
            Assert.Equal(said, realm.Claims.Place("ash", site.Dimension, site.Middle, site.Level - 1));
            Assert.Equal(said, realm.Claims.Place("ash", site.Dimension, site.First - 2, site.Level - 1));
            var land = realm.Claims.Place("ash", site.Dimension, Land.Around(site.First - 80), 300);
            if (land == ClaimOutcome.Granted) Assert.DoesNotContain(Enumerable.Range(site.First, site.Wide), x => realm.Claims.StrongholdOf("ash")!.Covers(Land.Around(x)));
            if (!site.IsHold) continue;
            // Once nobody lives there it is as good as anywhere.
            realm.Claims.Remove("ash");
            Assert.True(realm.Lands.Sites.Fall(site.Key));
            Assert.False(realm.Lands.Sites.Fall(site.Key));
            Assert.Equal(ClaimOutcome.Granted, realm.Claims.Place("ash", site.Dimension, site.Middle, site.Level - 1));
        }
    }

    [Fact]
    public void What_is_in_a_chest_is_found_once_and_is_worth_going_a_long_way_for()
    {
        foreach (var site in Some)
        {
            var realm = Any.NewRealm(site.Dimension, site.First - 10);
            foreach (var (at, worth) in site.Chests)
            {
                Assert.Equal(worth, realm.Lands.Sites.Unfound(site.Dimension, at));
                var chest = realm.Chests.Of(realm.Lands, site.Dimension, at)!;
                Assert.NotEmpty(chest.List);
                Assert.Null(realm.Lands.Sites.Unfound(site.Dimension, at));
                foreach (var (item, count) in chest.List.ToArray()) chest.TryTake(item, count);
                Assert.Empty(realm.Chests.Of(realm.Lands, site.Dimension, at)!.List);
            }
        }
        output.WriteLine(string.Join('\n', from worth in Enumerable.Range(0, 4) from far in new[] { 8, 48 } select $"worth {worth}, {far} away: {string.Join(", ", Full(worth, far).Select(h => $"{h.Count} {(h.Item.AsGear is var (g, m) ? $"{m} {g}" : h.Item.AsTile?.ToString() ?? h.Item.AsGood?.ToString() ?? h.Item.AsPart?.ToString() ?? "sealed card")}"))}"));

        IReadOnlyList<(Item Item, int Count)> Full(int worth, int far)
        {
            var realm = Any.NewRealm();
            var site = realm.Lands.Sites.Somewhere(Town.Dimension, far, far, s => s.Kind == SiteKind.Fortress, 1)!;
            return Hoards.In(realm.Lands, site, site.Chests.First().At, worth, card => realm.Sealed.Make(new(card, Hoards.LongGone)));
        }
    }

    [Fact]
    public void The_cart_in_a_mine_goes_all_the_way_down_and_up_again()
    {
        foreach (var mine in Some.Where(s => s.Kind == SiteKind.Mine).Take(3))
        {
            var realm = Any.NewRealm(mine.Dimension, mine.Door);
            var ash = Any.Enter(realm, "ash");
            for (var n = 0; n < 30; n++) realm.Step(Tick);
            var cart = Assert.Single(realm.Lands.Machines.In(mine.Dimension));
            Assert.Equal(MachineKind.Cart, cart.Kind);
            int[] stops = [.. mine.Stops];
            bool IsAt(int x, int row) => realm.Lands.Machines.In(mine.Dimension).Single() is { IsSettled: true } m && m.Motion.At == new Spot(x, row);
            foreach (var stop in new[] { stops[^1], stops[0], stops[1] })
            {
                var row = mine.Track.First(t => t.X == stop).Row;
                var told = new List<NoticeKind>();
                realm.Told += (_, notice) => told.Add(notice.Kind);
                ash.Journey.Body.State = new BodyState(stop + 0.5, row + 1, 0, 0, true, 1);
                realm.Work(ash, new Spot(stop, row - 2));
                ash.Journey.Body.State = new BodyState(mine.Door + 0.5, mine.Level, 0, 0, true, 1);
                for (var n = 0; n < 60 * 90 && !IsAt(stop, row); n++) realm.Step(Tick);
                Assert.True(IsAt(stop, row), $"it never got to {Land.Around(stop - mine.First)}, but to {cart.Motion}: {string.Join(' ', told)}");
            }
        }
    }

    [Fact]
    public void A_square_of_a_ruin_is_the_same_whether_or_not_the_rest_of_its_column_has_been_made()
    {
        foreach (var site in Some)
        {
            var realm = Any.NewRealm(site.Dimension, site.Door);
            var lands = realm.Lands;
            Assert.Null(lands.InSite(site.Dimension, new Spot(site.First - 1, site.Level)));
            var dug = new Spot(site.Middle, site.Level - 1);
            lands.Change(site.Dimension, dug.X, dug.Row, Tile.Lamp);
            for (var x = site.First; x < site.First + site.Wide; x += 3)
                for (var row = site.Level - 20; row < site.Level + 140; row++)
                    if (lands.InSite(site.Dimension, new Spot(x, row)) is { } tile) Assert.Equal(lands.At(site.Dimension, x)[row], tile);
            Assert.Equal(Tile.Lamp, lands.InSite(site.Dimension, dug));
        }
    }

    [Fact]
    public void Where_somebody_has_dug_the_track_out_from_under_it_no_cart_is_set_down()
    {
        var mine = Some.First(s => s.Kind == SiteKind.Mine);
        var realm = Any.NewRealm(mine.Dimension, mine.Door);
        var at = mine.Track.ElementAt(12);
        realm.Lands.Change(mine.Dimension, at.X, at.Row + 1, Tile.Air);
        Any.Enter(realm, "ash");
        for (var n = 0; n < 30; n++) realm.Step(Tick);
        Assert.Empty(realm.Lands.Machines.In(mine.Dimension));
    }
}
