using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Xunit.Abstractions;

namespace Shadows.Core.Tests;

/// <summary>Who lives in holds, and who comes from them, and to whom.</summary>
public class BanditTests(ITestOutputHelper output)
{
    private const double Tick = 1 / 60.0;

    private static readonly Site[] Holds =
        [.. Enumerable.Range(0, 9).Select(n => new Sites(Any.Land).Somewhere(Town.Dimension, 8 + 2 * n, 14 + 3 * n, s => s.IsHold, 70 + n)).OfType<Site>()];

    /// <summary>
    /// Somebody with a stone of their own so many clicks from a hold and from no other, with a floor to stand on and a roof over the stone.
    /// </summary>
    private static (Realm Realm, Traveller Ash, Stronghold Land, Site Hold, List<Notice> Told) Neighbour(int clicks, Mode mode = Mode.Normal, bool isCorrupted = false, bool hasWalls = false)
    {
        foreach (var hold in Holds)
            foreach (var dial in Enum.GetValues<Dial>())
            {
                var id = hold.Dimension.Turn(dial, clicks);
                var realm = Any.NewRealm(id, 0, mode);
                for (var reach = 0; isCorrupted && !realm.Lands.HasGone(hold); reach++) realm.Lands.Blight.Reach = reach;
                Site[] near = [.. realm.Lands.Sites.HoldsBeside(id)];
                if (clicks switch { 0 => near.Count(h => h.Dimension == id) != 1, 1 => near.Length != 1 || near[0].Key != hold.Key, _ => near.Length > 0 }) continue;
                if (Enumerable.Range(20, 3900).Where(x => x % 7 == 0).Cast<int?>().FirstOrDefault(x => IsLevel(realm.Lands, id, x!.Value)) is not { } west) continue;
                var floor = realm.Lands.At(id, west + 40).Surface;
                for (var x = west; x < west + 80; x++)
                {
                    for (var row = realm.Lands.At(id, x).Surface - 14; row < floor; row++) realm.Lands.Change(id, x, row, Tile.Air);
                    for (var row = floor; row < floor + 6; row++) if (!realm.Lands.At(id, x)[row].IsSolid()) realm.Lands.Change(id, x, row, Tile.Dirt);
                }
                var ash = Any.Enter(realm, "ash");
                if (realm.Claims.Place("ash", id, west + 40, floor - 1) != ClaimOutcome.Granted) continue;
                realm.Lands.Change(id, west + 40, floor - 1, Tile.ClaimStone);
                realm.Lands.Change(id, west + 43, floor - 1, Tile.Chest);
                realm.Stock(id, new Spot(west + 43, floor - 1), Tile.Gold, 30);
                if (hasWalls)
                {
                    foreach (var x in new[] { west + 32, west + 48 }) for (var up = 1; up <= 9; up++) realm.Lands.Change(id, x, floor - up, Tile.Wood);
                    for (var x = west + 32; x <= west + 48; x++) realm.Lands.Change(id, x, floor - 10, Tile.Wood);
                }
                ash.Journey.Curtain.Jump(id, west + 37);
                ash.Journey.Body.State = new BodyState(west + 37.5, floor, 0, 0, true, 1);
                var told = new List<Notice>();
                realm.Told += (_, notice) => told.Add(notice);
                return (realm, ash, realm.Claims.StrongholdOf("ash")!, hold, told);
            }
        throw new InvalidOperationException($"There is nowhere {clicks} from a hold to live.");

        static bool IsLevel(Lands lands, DimensionId id, int west)
        {
            if (lands.Sites.In(id).Any(s => !s.IsUnder && s.IsNear(west + 40, 150)) || lands.Town.IsNear(west + 40, 300)) return false;
            var rows = Enumerable.Range(west - 20, 120).Where(x => x % 5 == 0).Select(x => lands.At(id, x)).ToArray();
            return rows.Max(c => c.Surface) - rows.Min(c => c.Surface) <= 12 && rows.All(c => c[c.Surface - 1] != Tile.Water);
        }
    }

    private static void Run(Realm realm, Traveller who, double seconds, Action? each = null, Func<bool>? until = null)
    {
        for (var n = 0; n < seconds * 60 && until?.Invoke() != true; n++)
        {
            realm.Act(who, new Intent());
            realm.Step(Tick);
            each?.Invoke();
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Only_a_stronghold_in_the_same_dimension_as_a_hold_or_a_click_from_it_is_ever_raided(int clicks)
    {
        var (realm, ash, _, _, told) = Neighbour(clicks);
        realm.ExpectRaid("ash", 1);
        Run(realm, ash, 4);
        Assert.Equal(clicks <= 1, told.Exists(n => n.Kind == NoticeKind.RaidComing));
        Assert.Equal(clicks <= 1, realm.Beasts.Any(b => b.Kind.IsBandit()));
        Assert.Equal(clicks <= 1, realm.Raid("ash"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Once_the_corruption_has_got_into_them_they_come_from_up_to_three_clicks_away(int clicks)
    {
        var (realm, ash, land, hold, told) = Neighbour(clicks, isCorrupted: true);
        Assert.Equal(clicks, land.Dimension.ClicksTo(hold.Dimension));
        Run(realm, ash, 1.5);
        realm.ExpectRaid("ash", 1);
        Run(realm, ash, 4);
        Assert.Equal(1, Assert.Single(told, n => n.Kind == NoticeKind.RaidComing).B);
        var raiders = realm.Beasts.Where(b => b.Duty?.Raid is not null).ToArray();
        Assert.NotEmpty(raiders);
        Assert.All(raiders, r => Assert.True(r.IsCorrupted));
        // There may be more of them about than the ones that were looked for.
        var from = Assert.Single(raiders.Select(r => r.Duty!.Raid!.Hold).Distinct());
        Assert.True(realm.Lands.HasGone(from) && realm.Lands.Sites.Stands(from));
        Assert.InRange(from.Dimension.ClicksTo(land.Dimension), clicks <= 1 ? 0 : 2, clicks <= 1 ? 1 : 3);
        // Whoever has set down their stone near a hold was told so then. Of these there was nothing to tell until now.
        Assert.Equal(clicks <= 1 ? [] : new[] { 1 }, told.Where(n => n.Kind == NoticeKind.BanditsNear).Select(n => n.A));
    }

    [Fact]
    public void Every_dimension_two_or_three_clicks_away_is_looked_at_once_and_a_hold_is_the_same_however_it_is_looked_for()
    {
        foreach (var roll in new[] { 0, 1, 12345, -7 })
        {
            var all = Sites.FurtherFrom(Any.Middle, roll).ToArray();
            Assert.Equal(all.Length, all.Distinct().Count());
            Assert.All(all, id => Assert.InRange(id.ClicksTo(Any.Middle), 2, 3));
            // Two on one dial or on two of them, and three on one, two or three.
            Assert.Equal(24 + 264 + 24 + 528 + 1760, all.Length);
        }
        var (whole, quick) = (new Sites(Any.Land), new Sites(Any.Land));
        var holds = 0;
        foreach (var id in Sites.FurtherFrom(Any.Middle, 5).Take(500))
        {
            var hold = quick.HoldIn(id);
            Assert.Equal(whole.In(id).FirstOrDefault(s => s.IsHold)?.Key, hold?.Key);
            holds += hold is null ? 0 : 1;
        }
        Assert.InRange(holds, 5, 250);
    }

    [Fact]
    public void Nobody_is_raided_while_they_are_out_or_within_their_first_ten_minutes()
    {
        var (realm, ash, land, _, told) = Neighbour(1);
        Run(realm, ash, 5);
        Assert.InRange(Assert.Single(realm.Outlaws.State).Left, 590, 1200);
        realm.ExpectRaid("ash", 3);
        ash.Journey.Body.State = ash.Journey.Body.State with { X = land.First - 200 };
        Run(realm, ash, 8);
        Assert.Equal(3, Assert.Single(realm.Outlaws.State).Left);
        Assert.DoesNotContain(told, n => n.Kind == NoticeKind.RaidComing);
        // And when they are, there is time before the next.
        ash.Journey.Body.State = ash.Journey.Body.State with { X = land.First + land.Wide / 2 };
        Run(realm, ash, 5);
        Assert.Contains(told, n => n.Kind == NoticeKind.RaidComing);
        Assert.InRange(Assert.Single(realm.Outlaws.State).Left, 1190, 2400);
    }

    [Fact]
    public void Nobody_comes_from_a_hold_that_has_fallen()
    {
        var (realm, ash, _, hold, told) = Neighbour(1);
        realm.Lands.Sites.Fall(hold.Key);
        realm.ExpectRaid("ash", 1);
        Run(realm, ash, 4);
        Assert.False(realm.Raid("ash"));
        Assert.DoesNotContain(told, n => n.Kind == NoticeKind.RaidComing);
    }

    [Fact]
    public void They_are_harder_once_the_corruption_has_them_and_there_are_more_of_them()
    {
        var parties = new[] { false, true }.Select(isCorrupted =>
        {
            var (realm, _, _, _, told) = Neighbour(1, isCorrupted: isCorrupted);
            Assert.True(realm.Raid("ash"));
            Assert.Equal(isCorrupted ? 1 : 0, Assert.Single(told, n => n.Kind == NoticeKind.RaidComing).B);
            var party = realm.Beasts.Where(b => b.Kind.IsBandit()).ToArray();
            Assert.All(party, b => Assert.Equal(isCorrupted, b.IsCorrupted));
            return party;
        }).ToArray();
        var (normal, harder) = (parties[0], parties[1]);
        output.WriteLine($"{normal.Length} normal, {harder.Length} corrupted");
        Assert.True(harder.Length > normal.Length);
        foreach (var kind in new[] { BeastKind.Bandit, BeastKind.BanditArcher })
        {
            var (a, b) = (normal.First(r => r.Kind == kind), harder.First(r => r.Kind == kind));
            output.WriteLine($"{kind}: {a.FullHealth:0} health and {a.Harm:0} harm, {b.FullHealth:0} and {b.Harm:0} once corrupted");
            Assert.True(b.FullHealth > a.FullHealth * 1.5 && b.Harm > a.Harm * 1.3 && b.Body.Build.Run > a.Body.Build.Run);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void In_a_normal_world_they_can_fight_but_neither_break_in_nor_take_anything(bool isHome)
    {
        var (realm, ash, land, _, told) = Neighbour(0, hasWalls: true);
        var was = Walls(realm, land);
        Assert.True(realm.Raid("ash"));
        var hurt = 0.0;
        Run(realm, ash, 200, () =>
        {
            hurt = Math.Max(hurt, 1 - ash.Journey.Health / ash.Journey.Character.FullHealth);
            if (!isHome && ash.Journey.Here == land.Dimension) ash.Journey.Body.State = ash.Journey.Body.State with { X = land.First - 500, Feet = 100, SpeedY = 0 };
        }, () => told.Exists(n => n.Kind == NoticeKind.RaidOver));
        Assert.Equal(2, Assert.Single(told, n => n.Kind == NoticeKind.RaidOver).A);
        Assert.Equal(was, Walls(realm, land));
        Assert.Equal(30, realm.Chests.Filled.Single(c => c.Dimension == land.Dimension).Holds[Tile.Gold]);
        Assert.Equal(0, hurt);
        Assert.DoesNotContain(realm.Beasts, b => b.Kind.IsBandit());
    }

    private static Tile[] Walls(Realm realm, Stronghold land) => [.. from x in Enumerable.Range(land.First, land.Wide) let column = realm.Lands.At(land.Dimension, x) from row in Enumerable.Range(0, Column.Height) select column[row]];

    [Fact]
    public void Someone_in_the_open_has_a_fight_on_their_hands()
    {
        var (realm, ash, _, _, told) = Neighbour(0);
        Assert.True(realm.Raid("ash"));
        var seen = 0;
        Run(realm, ash, 60, () => seen = Math.Max(seen, realm.FlightsAround(ash).Count(f => f.Kind == MissileKind.Arrow)), () => told.Exists(n => n.Kind == NoticeKind.Fell));
        Assert.True(seen > 0, "nobody shot at them");
        Assert.Contains(told, n => n.Kind == NoticeKind.Fell && n.A is > 0 && ((BeastKind)((n.A & ~Notice.Corrupted) - 1)).IsBandit());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void In_a_hardcore_world_they_break_in_and_what_they_take_is_in_their_hold(bool isBuried)
    {
        var (realm, ash, land, hold, told) = Neighbour(1, Mode.Hardcore, hasWalls: true);
        if (isBuried)
        {
            // Down in a cellar with no way into it.
            var (stone, row) = (land.Claims[0].X, land.Claims[0].Row);
            Assert.Equal(30, Assert.Single(realm.Chests.Break(land.Dimension, new Spot(stone + 3, row))).Count);
            realm.Lands.Change(land.Dimension, stone + 3, row, Tile.Air);
            for (var x = stone + 1; x < stone + 6; x++) for (var r = row + 2; r < row + 7; r++) realm.Lands.Change(land.Dimension, x, r, Tile.Air);
            for (var x = stone; x < stone + 7; x++) realm.Lands.Change(land.Dimension, x, row + 7, Tile.Stone);
            realm.Lands.Change(land.Dimension, stone + 3, row + 6, Tile.Chest);
            realm.Stock(land.Dimension, new Spot(stone + 3, row + 6), Tile.Gold, 30);
        }
        var was = Walls(realm, land);
        Assert.True(realm.Raid("ash"));
        // Nobody to stop them, but somebody about.
        ash.Journey.Body.State = ash.Journey.Body.State with { X = land.First - 25.5 };
        var time = 0.0;
        Run(realm, ash, 320, () =>
        {
            time += Tick;
            ash.Journey.Body.State = new BodyState(land.First - 25.5, 60, 0, 0, true, 1);
        }, () => told.Exists(n => n.Kind == NoticeKind.RaidOver));
        output.WriteLine($"over after {time:0} seconds: {string.Join(", ", told)}");
        Assert.Contains(told, n => n.Kind == NoticeKind.Plundered);
        Assert.Equal(1, Assert.Single(told, n => n.Kind == NoticeKind.RaidOver).A);
        var broken = was.Zip(Walls(realm, land)).Count(w => w.First != w.Second);
        Assert.InRange(broken, 1, 60);
        Assert.Equal(Tile.ClaimStone, realm.Lands.At(land.Dimension, land.Claims[0].X)[land.Claims[0].Row]);
        // It is somewhere, all of it.
        var left = realm.Chests.Filled.Where(c => c.Dimension == land.Dimension && land.Covers(c.X)).Sum(c => c.Holds.GetValueOrDefault(Tile.Gold));
        var taken = 30 - left;
        Assert.InRange(taken, 1, 30);
        var fresh = Any.NewRealm(hold.Dimension, hold.First - 10, Mode.Hardcore);
        int InHold(Realm r) => hold.Chests.Sum(c => r.Chests.Of(r.Lands, hold.Dimension, c.At)!.Holds.GetValueOrDefault(Tile.Gold));
        Assert.Equal(taken, InHold(realm) - InHold(fresh));
    }

    [Fact]
    public void A_raider_who_is_brought_down_drops_what_they_took_and_their_leader_the_way_to_their_hold()
    {
        var (realm, ash, land, hold, told) = Neighbour(1, Mode.Hardcore);
        Assert.True(realm.Raid("ash"));
        Run(realm, ash, 200, () => ash.Journey.Body.State = new BodyState(land.First - 25.5, 60, 0, 0, true, 1), () => told.Exists(n => n.Kind == NoticeKind.Plundered));
        Assert.Contains(told, n => n.Kind == NoticeKind.Plundered);
        foreach (var raider in realm.Beasts.Where(b => b.Kind.IsBandit()).ToArray()) realm.Wound(raider, 1e6, "ash");
        Run(realm, ash, 1);
        Assert.Equal(0, Assert.Single(told, n => n.Kind == NoticeKind.RaidOver).A);
        Assert.Equal(30, realm.Chests.Filled.Where(c => c.Dimension == land.Dimension).Sum(c => c.Holds.GetValueOrDefault(Tile.Gold)) + realm.Bundles.Sum(b => b.Holds.Where(h => h.Item == Tile.Gold).Sum(h => h.Count)));
        var card = Assert.Single(realm.Bundles.SelectMany(b => b.Holds), h => h.Item.AsSealed is not null).Item;
        Assert.Equal(hold.Dimension, realm.Sealed[card]!.Card.Dimension);
    }

    [Fact]
    public void Everyone_in_a_hold_is_at_their_post_and_when_their_chief_is_dead_it_has_fallen()
    {
        foreach (var hold in Holds.Take(3))
        {
            var realm = Any.NewRealm(hold.Dimension, hold.First - 40);
            var ash = Any.Enter(realm, "ash");
            var told = new List<Notice>();
            realm.Told += (_, notice) => told.Add(notice);
            Run(realm, ash, 0.6);
            var garrison = realm.Beasts.Where(b => b.Kind.IsBandit()).ToArray();
            Assert.Equal(hold.Posts.Count(), garrison.Length);
            Assert.Single(garrison, b => b.Kind == BeastKind.BanditChief);
            Assert.Contains(garrison, b => b.Kind == BeastKind.BanditArcher);
            foreach (var guard in garrison) Assert.Contains(hold.Posts, p => Math.Abs(Land.Between(p.At.X + 0.5, guard.Body.X)) < 1.5 && Math.Abs(p.At.Row + 1 - guard.Body.Feet) < 1.5);

            // Whoever is dead stays dead, however long anybody is away.
            realm.Wound(garrison.First(b => b.Kind == BeastKind.Bandit), 1e6, "ash");
            Run(realm, ash, 5, () => ash.Journey.Body.State = new BodyState(hold.First - 700, 60, 0, 0, true, 1));
            Assert.DoesNotContain(realm.Beasts, b => b.Kind.IsBandit());
            ash.Journey.Body.State = ash.Journey.Body.State with { X = hold.First - 40 };
            Run(realm, ash, 1);
            Assert.Equal(garrison.Length - 1, realm.Beasts.Count(b => b.Kind.IsBandit()));
            Assert.DoesNotContain(told, n => n.Kind == NoticeKind.HoldFallen);

            realm.Wound(realm.Beasts.Single(b => b.Kind == BeastKind.BanditChief), 1e6, "ash");
            Assert.Contains(told, n => n.Kind == NoticeKind.HoldFallen);
            Assert.True(realm.Lands.Sites.HasFallen(hold));
            Assert.DoesNotContain(realm.Lands.Sites.HoldsBeside(hold.Dimension), h => h.Key == hold.Key);
            Assert.Contains(realm.Bundles.SelectMany(b => b.Holds), h => h.Item == Tile.Gold && h.Count >= 4);
        }
    }

    [Fact]
    public void What_became_of_every_ruin_and_hold_and_when_the_next_raid_is_are_kept()
    {
        var (realm, ash, land, hold, _) = Neighbour(1);
        realm.ExpectRaid("ash", 321.5);
        realm.Lands.Sites.Slay(hold.Key, 0b101);
        var other = Holds.First(h => h.Key != hold.Key);
        realm.Lands.Sites.Fall(other.Key);
        var (found, _) = hold.Chests.First();
        realm.Chests.Of(realm.Lands, hold.Dimension, found)!.TryTake(realm.Chests.Of(realm.Lands, hold.Dimension, found)!.List[0].Item, 1);
        var mine = new Sites(Any.Land).Somewhere(Town.Dimension, 6, 20, s => s.Kind == SiteKind.Mine, 3)!;
        MineWorks.Start(realm.Lands, realm.Chests, mine);

        using var save = new MemoryStream();
        SavedRealm.Write(save, realm);
        var bytes = save.ToArray();
        var back = SavedRealm.Read(new MemoryStream(bytes));
        Assert.Equal(321.5, Assert.Single(back.Outlaws.State).Left);
        Assert.True(back.Lands.Sites.IsSlain(hold, 0) && !back.Lands.Sites.IsSlain(hold, 1) && back.Lands.Sites.IsSlain(hold, 2));
        Assert.True(back.Lands.Sites.HasFallen(other) && !back.Lands.Sites.HasFallen(hold));
        Assert.Null(back.Lands.Sites.Unfound(hold.Dimension, found));
        Assert.Equal(realm.Chests.Of(realm.Lands, hold.Dimension, found)!.List, back.Chests.Of(back.Lands, hold.Dimension, found)!.List);
        Assert.Equal(MachineKind.Cart, Assert.Single(back.Lands.Machines.In(mine.Dimension)).Kind);
        using var again = new MemoryStream();
        SavedRealm.Write(again, back);
        Assert.Equal(bytes, again.ToArray());
    }
}
