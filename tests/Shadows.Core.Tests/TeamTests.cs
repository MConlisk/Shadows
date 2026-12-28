using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

public class TeamTests
{
    private const int Row = 300;
    private static readonly string[] Names = [.. Enumerable.Range(0, TeamBook.Most).Select(n => $"p{n}")];

    /// <summary>Where a stone can go beside another: x and rows down.</summary>
    private static readonly (int X, int Row)[] Sides = [(-1, 0), (1, 0), (0, -1), (0, 1), (-1, 1), (1, -1), (1, 1), (-1, -1)];

    [Fact]
    public void Two_people_have_to_want_it_and_it_makes_no_difference_who_asks_first()
    {
        var teams = new TeamBook();
        Assert.Equal(TeamOutcome.Nothing, teams.Ask("ash", "ash"));
        Assert.Equal(TeamOutcome.Asked, teams.Ask("ash", "birch"));
        Assert.Equal(TeamOutcome.Nothing, teams.Ask("ash", "birch"));
        Assert.False(teams.AreTogether("ash", "birch"));
        Assert.Equal(TeamOutcome.Joined, teams.Ask("birch", "ash"));
        Assert.Equal(["ash", "birch"], teams.Of("birch"));
        // Someone can ask to be let into a team as well as be asked into one.
        Assert.Equal(TeamOutcome.Asked, teams.Ask("cedar", "birch"));
        Assert.Equal(TeamOutcome.Joined, teams.Ask("birch", "cedar"));
        Assert.Equal(["ash", "birch", "cedar"], teams.Of("ash"));

        Join(teams, "elm", "fir");
        Assert.Equal(TeamOutcome.Elsewhere, teams.Ask("elm", "ash"));
        Assert.False(teams.AreTogether("elm", "ash"));
        Assert.Equal(2, teams.All.Count());

        // Whoever has been there longest leads next, and one alone is no team.
        Assert.True(teams.Leave("ash"));
        Assert.Equal(["birch", "cedar"], teams.Of("cedar"));
        Assert.True(teams.Leave("cedar"));
        Assert.Empty(teams.Of("birch"));
        Assert.False(teams.Leave("birch"));
    }

    [Fact]
    public void What_was_asked_is_forgotten_when_someone_goes_or_joins_another_team()
    {
        var teams = new TeamBook();
        teams.Ask("ash", "birch");
        teams.Forget("ash");
        Assert.Equal(TeamOutcome.Asked, teams.Ask("birch", "ash"));
        Join(teams, "cedar", "birch");
        Assert.Equal(TeamOutcome.Asked, teams.Ask("ash", "birch"));
        Assert.Empty(teams.Of("ash"));
    }

    [Fact]
    public void A_team_has_room_for_so_many()
    {
        var teams = new TeamBook();
        foreach (var name in Names[1..]) Join(teams, Names[0], name);
        Assert.Equal(TeamBook.Most, teams.Of(Names[3]).Count);
        Assert.Equal(TeamOutcome.Full, teams.Ask(Names[2], "ash"));
        Assert.Equal(TeamOutcome.Full, teams.Ask("ash", Names[2]));
    }

    /// <summary>However a row is built, it holds what its stones would hold apart, and on the sides they were set on.</summary>
    [Fact]
    public void Stones_in_a_row_hold_together_all_that_each_would_hold_alone() =>
        Gen.Select(Gen.Int[0, Land.Width - 1], Gen.Int[0, 60].Array[1, TeamBook.Most], Gen.Bool.Array[TeamBook.Most]).Sample((x, grown, isWest) =>
        {
            var claims = Together(grown.Length);
            var (west, east) = (x, x);
            for (var n = 0; n < grown.Length; n++)
            {
                if (grown[n] > 0) claims.Grow(Names[n], grown[n]);
                Assert.Equal(ClaimOutcome.Granted, claims.Place(Names[n], Any.Middle, n == 0 ? x : isWest[n] ? --west : ++east, Row));
            }
            var land = Assert.Single(claims.Strongholds);
            Assert.Equal(grown.Sum(g => 2 * (ClaimBook.FirstReach + g) + 1), land.Wide);
            int Reach(int n) => ClaimBook.FirstReach + grown[n];
            var onWest = Reach(0) + Enumerable.Range(1, grown.Length - 1).Where(n => isWest[n]).Sum(n => 2 * Reach(n) + 1);
            Assert.Equal(Land.Around(x - onWest), land.First);
        });

    [Fact]
    public void A_stone_above_or_below_the_others_adds_to_both_sides()
    {
        var claims = Together(4);
        Assert.Equal(ClaimOutcome.Granted, claims.Place("p0", Any.Middle, 500, Row));
        Assert.Equal(ClaimOutcome.Granted, claims.Place("p1", Any.Middle, 500, Row - 1));
        Assert.Equal((452, 97), (claims.StrongholdOf("p1")!.First, claims.StrongholdOf("p1")!.Wide));
        // Land that has grown goes on growing where it was.
        claims.Place("p2", Any.Middle, 501, Row);
        claims.Grow("p1", 5);
        claims.Grow("p2", 5);
        Assert.Equal((29, 29, 0, 58), (claims.Of("p1")!.West, claims.Of("p1")!.East, claims.Of("p2")!.West, claims.Of("p2")!.East));
        Assert.Equal((447, 501 + 24 + 29 + 58), (claims.StrongholdOf("p0")!.First, claims.StrongholdOf("p0")!.First + claims.StrongholdOf("p0")!.Wide - 1));
        // Not touching, it isn't a part of it, and the land is taken.
        Assert.Equal(ClaimOutcome.Apart, claims.Place("p3", Any.Middle, 503, Row));
        Assert.Equal(ClaimOutcome.TooClose, claims.Place("ash", Any.Middle, 502, Row));
        Assert.Equal(ClaimOutcome.Granted, claims.Place("p3", Any.Middle, 502, Row + 1));
    }

    [Fact]
    public void Where_a_neighbour_leaves_no_room_on_one_side_it_all_goes_on_the_other_and_with_none_at_all_the_stone_stays_in_hand()
    {
        var claims = Together(4);
        claims.Place("p0", Any.Middle, 500, Row);
        claims.Place("ash", Any.Middle, 500 + 24 + 25, Row);
        Assert.Equal(ClaimOutcome.TooClose, claims.Place("p1", Any.Middle, 501, Row));
        Assert.Single(claims.StrongholdOf("p0")!.Claims);
        Assert.Equal(ClaimOutcome.Granted, claims.Place("p1", Any.Middle, 500, Row - 1));
        Assert.Equal((48, 0), (claims.Of("p1")!.West, claims.Of("p1")!.East));
        // To the west there are 30 columns before the next neighbour, and the stone stands in one of them.
        claims.Place("birch", Any.Middle, 500 - 24 - 48 - 30 - 25, Row);
        Assert.Equal(ClaimOutcome.Granted, claims.Place("p2", Any.Middle, 499, Row));
        Assert.Equal(29, claims.Of("p2")!.West);
        Assert.Equal(ClaimOutcome.TooClose, claims.Place("p3", Any.Middle, 500, Row + 1));
    }

    /// <summary>A stone lost is only what it added lost: no other stone holds a column less, and no land moves.</summary>
    [Fact]
    public void Whichever_stone_is_broken_only_what_it_added_is_lost() =>
        Gen.Select(Gen.Int[0, Land.Width - 1], Gen.Select(Gen.Int[0, 7], Gen.Int[0, 7], Gen.Int[0, 80]).Array[2, TeamBook.Most], Gen.Int[20, 400], Gen.Int[0, 7]).Sample((x, stones, neighbour, lost) =>
        {
            var claims = Together(stones.Length);
            claims.Place(Names[0], Any.Middle, x, Row);
            claims.Place("ash", Any.Middle, x + neighbour, Row);
            for (var n = 1; n < stones.Length; n++)
            {
                var (beside, side, grown) = stones[n];
                if (grown > 0) claims.Grow(Names[n], grown);
                if (claims.Of(Names[beside % n]) is not { } other) continue;
                claims.Place(Names[n], Any.Middle, other.X + Sides[side].X, other.Row + Sides[side].Row);
                if (grown % 3 == 0) claims.Grow(Names[beside % n], 1 + grown);
            }
            var before = claims.StrongholdOf(Names[0])!;
            var broken = before.Claims[lost % before.Claims.Count];
            var held = Columns(before);
            Assert.True(claims.Remove(broken.Holder));
            Assert.Null(claims.Of(broken.Holder));
            if (before.Claims.Count == 1)
            {
                Assert.Null(claims.At(Any.Middle, broken.X));
                return;
            }
            var after = claims.StrongholdOf(before.Claims.First(c => c != broken).Holder)!;
            Assert.Equal(before.Claims.Where(c => c != broken), after.Claims);
            var left = Columns(after);
            Assert.Subset(held, left);
            // What it added, and the column it stood in if none of the others is there or beyond.
            Assert.InRange(held.Count - left.Count, broken.West + broken.East, broken.West + broken.East + Stronghold.MostAcross - 1);
            if (after.Claims.Any(c => c.X == broken.X)) Assert.Equal(broken.West + broken.East, held.Count - left.Count);
            Assert.All(after.Claims, c => Assert.Contains(c.X, left));
        });

    /// <summary>Teams form and break up, and stones are set down, taken up and grown, in any order at all.</summary>
    [Fact]
    public void Whatever_teams_do_no_two_strongholds_overlap_and_none_is_held_by_strangers() =>
        Gen.Select(Gen.Int[0, 7], Gen.Int[0, 9], Gen.Int[0, 7], Gen.Int[0, 300]).Array[10, 80].Sample(deeds =>
        {
            var realm = Any.NewRealm();
            var all = Names.Select(n => Any.Enter(realm, n)).ToArray();
            var claims = realm.Claims;
            foreach (var (who, deed, with, far) in deeds)
            {
                var (me, other) = (Names[who], Names[with]);
                switch (deed)
                {
                    case < 2:
                        realm.TeamUp(all[who], other);
                        realm.TeamUp(all[with], me);
                        break;
                    case 2: realm.PartWith(all[who], other); break;
                    case 3: claims.Remove(me); break;
                    case 4: claims.Grow(me, 1 + far); break;
                    case 5: claims.Place(me, Any.Middle, 4000 + 5 * far, Row); break;
                    default:
                        if (claims.Of(other) is { } stone) claims.Place(me, Any.Middle, stone.X + Sides[far % 8].X, stone.Row + Sides[far % 8].Row);
                        break;
                }
                var owners = new Dictionary<int, Stronghold>();
                foreach (var land in claims.Strongholds)
                {
                    Assert.True(land.Wide <= Stronghold.MostWide);
                    Assert.All(land.Claims, c => Assert.True(claims.Teams.AreTogether(c.Holder, land.Claims[0].Holder)));
                    foreach (var x in Columns(land)) Assert.True(owners.TryAdd(x, land), $"{x} is held twice");
                    Assert.All(land.Claims, c => Assert.Same(land, claims.At(Any.Middle, c.X)));
                }
                Assert.Equal(claims.All.Count(), claims.Strongholds.Sum(l => l.Claims.Count));
            }
            // And all of it survives being saved.
            var back = Again(realm).Claims;
            Assert.Equal(Describe(claims), Describe(back));
        }, iter: 60);

    [Fact]
    public void A_stronghold_can_grow_to_half_a_dimension_and_no_further()
    {
        var claims = Together(8);
        for (var n = 0; n < 8; n++)
        {
            claims.Grow(Names[n], 1000);
            Assert.Equal(n < 4 ? ClaimOutcome.Granted : ClaimOutcome.Widest, claims.Place(Names[n], Any.Middle, 100 + Math.Min(n, 4), Row));
        }
        Assert.Equal(Stronghold.MostWide, claims.StrongholdOf("p0")!.Wide);
        Assert.Equal(Stronghold.MostWide, Columns(claims.StrongholdOf("p0")!).Count);
        claims.Remove("p1");
        Assert.Equal(ClaimOutcome.Granted, claims.Place("p6", Any.Middle, 101, Row));
    }

    /// <summary>Or a team could hold any amount of land by leaving one stone behind and moving the others along past each other.</summary>
    [Fact]
    public void Land_cannot_be_stretched_by_walking_stones_along()
    {
        var claims = Together(3);
        claims.Place("p0", Any.Middle, 0, Row);
        claims.Place("p1", Any.Middle, 1, Row);
        for (var x = 2; x < 200; x++)
        {
            var mover = x % 2 == 0 ? "p2" : "p1";
            claims.Remove(mover);
            claims.Place(mover, Any.Middle, x, Row);
        }
        Assert.InRange(claims.StrongholdOf("p0")!.Wide, 1, 3 * 48 + Stronghold.MostAcross);
    }

    [Fact]
    public void Shadow_never_cuts_a_stronghold_in_two_however_you_walk() =>
        Gen.Select(Gen.Int[-150, 150], Gen.Int[0, 7].Array[1, 5], Gen.Select(Gen.Int[-90, 90], Gen.Int[-1, 1]).Array[1, 40]).Sample((x, sides, moves) =>
        {
            var claims = Together(sides.Length + 1);
            claims.Place(Names[0], Any.Middle, x, Row);
            for (var n = 0; n < sides.Length; n++)
                if (claims.Of(Names[n]) is { } last) claims.Place(Names[n + 1], Any.Middle, last.X + Sides[sides[n]].X, last.Row + Sides[sides[n]].Row);
            var curtain = new Curtain(Any.Middle.Turn(Dial.Grass, 1), -400, claims);
            var at = -400;
            foreach (var (by, way) in moves)
                for (var left = Math.Abs(by); left > 0; left--)
                {
                    at += Math.Sign(by);
                    curtain.Follow(at, way == 0 ? null : new Turning(Dial.Grass, way));
                    for (var c = at - Curtain.Reach; c < at + Curtain.Reach; c++) Assert.False(claims.Cuts(curtain.At(c), c, curtain.At(c + 1), c + 1), $"cut at {c}, standing at {at}");
                }
        }, iter: 200);

    [Fact]
    public void Teammates_build_dig_and_open_doors_and_chests_on_each_others_land_and_strangers_do_not()
    {
        foreach (var isTeam in new[] { true, false })
        {
            var realm = Any.NewRealm(mode: Mode.Hardcore);
            var (ash, birch) = (Any.Enter(realm, "ash"), Any.Enter(realm, "birch"));
            if (isTeam) TeamUp(realm, ash, birch);
            Wait(realm, ash, birch);
            realm.Claims.Place("ash", Any.Middle, 10, 200);
            var (x, floor) = (birch.Journey.Body.Column + 2, birch.Journey.ColumnAt(birch.Journey.Body.Column + 2).Surface);
            birch.Journey.Pack.Add(Tile.Stone, 5);
            Assert.Equal(isTeam, birch.Journey.CanPlace(new Spot(x, floor - 1), Tile.Stone));
            var ground = realm.Lands.At(Any.Middle, x)[floor];
            Assert.Equal(ground.DigTime()!.Value * Tools.Toil(ground, birch.Journey.Pack, birch.Journey.Character) * (isTeam ? 1 : ClaimBook.SiegeSlowness), birch.Journey.DigTime(new Spot(x, floor)), 3);
            realm.Lands.Change(Any.Middle, x, floor - 1, Tile.Chest);
            Assert.Equal(isTeam, birch.Journey.CanOpen(new Spot(x, floor - 1)));
            Assert.Equal(isTeam, birch.Journey.IsTheirs(birch.Journey.Ground!));

            for (var up = 1; up <= 12; up++) realm.Lands.Change(Any.Middle, x, floor - up, Tile.Door);
            for (var n = 0; n < 60; n++) realm.Act(birch, new Intent { Walk = 1 });
            Assert.Equal(isTeam, birch.Journey.Body.X > x);
        }
    }

    /// <summary>The whole of what a team decided on: two set their stones side by side, and a raider breaks one of them.</summary>
    [Fact]
    public void A_raider_who_breaks_one_stone_takes_only_its_share()
    {
        var realm = Any.NewRealm(mode: Mode.Hardcore);
        var (ash, birch, thief) = (Any.Enter(realm, "ash"), Any.Enter(realm, "birch"), Any.Enter(realm, "thief"));
        var told = new List<(string Who, Notice Notice)>();
        realm.Told += (t, notice) => told.Add((t.Name, notice));
        TeamUp(realm, ash, birch);
        Wait(realm, ash, birch, thief);
        var first = new Spot(2, ash.Journey.ColumnAt(2).Surface - 1);
        var second = first with { X = 3 };
        while (realm.Lands.At(Any.Middle, 3)[second.Row].IsSolid()) second = second with { Row = second.Row - 1 };
        realm.Act(ash, new Intent { Place = first, Holding = Tile.ClaimStone });
        var (outcome, wouldBe) = birch.Journey.ForeseeClaim(second)!.Value;
        realm.Act(birch, new Intent { Place = second, Holding = Tile.ClaimStone });
        Assert.Contains(("ash", new Notice(NoticeKind.Claimed, A: 49)), told);
        Assert.Contains(("birch", new Notice(NoticeKind.Combined, A: 98, B: 49)), told);
        Assert.Contains(("ash", new Notice(NoticeKind.Combined, "birch", 98, 49)), told);
        Assert.Equal((ClaimOutcome.Granted, 98), (outcome, wouldBe!.Wide));
        Assert.Equal(wouldBe.Claims, realm.Claims.StrongholdOf("ash")!.Claims);

        // Nobody else may take a stone up while they are in the team, and not slowly either.
        Assert.False(ash.Journey.CanDig(second));
        Assert.Equal("birch", ash.Journey.TeammatesStone(second)!.Holder);
        Assert.True(birch.Journey.CanDig(second));

        thief.Journey.Pack.Add(new Item(Gear.Pick, Grade.Wood));
        for (var n = 0; n < 60 * 40 && realm.Claims.Of("birch") is not null; n++) realm.Act(thief, new Intent { Dig = second });
        Assert.Contains(("birch", new Notice(NoticeKind.StoneBack, "thief")), told);
        Assert.Contains(("ash", new Notice(NoticeKind.TeamStoneGone, "birch", 49, 1)), told);
        Assert.Equal((1, 0, 0), (birch.Journey.Has(Tile.ClaimStone), ash.Journey.Has(Tile.ClaimStone), thief.Journey.Pack[Tile.ClaimStone]));
        Assert.Equal(49, realm.Claims.StrongholdOf("ash")!.Wide);
        Assert.False(realm.Claims.MayBuild("thief", Any.Middle, 2));
        Assert.Null(realm.Claims.At(Any.Middle, 2 + ClaimBook.FirstReach + 1));
        Assert.Equal(Tile.Air, realm.Lands.At(Any.Middle, 3)[second.Row]);

        // And birch can set it straight back.
        realm.Act(birch, new Intent());
        realm.Act(birch, new Intent { Place = second, Holding = Tile.ClaimStone });
        Assert.Equal(98, realm.Claims.StrongholdOf("ash")!.Wide);
    }

    [Fact]
    public void Whoever_leaves_a_team_takes_their_stone_and_its_share_with_them()
    {
        var realm = Any.NewRealm();
        var people = new[] { "ash", "birch", "cedar", "elm" }.Select(n => Any.Enter(realm, n)).ToArray();
        var (ash, birch, cedar, elm) = (people[0], people[1], people[2], people[3]);
        foreach (var other in people[1..]) TeamUp(realm, ash, other);
        foreach (var (t, n) in people[..3].Select((t, n) => (t, n)))
        {
            Assert.Equal(ClaimOutcome.Granted, realm.Claims.Place(t.Name, Any.Middle, 500 + n, Row));
            realm.Lands.Change(Any.Middle, 500 + n, Row, Tile.ClaimStone);
        }
        realm.Claims.Place("elm", Any.Middle, 900, Row);
        realm.Lands.Change(Any.Middle, 900, Row, Tile.ClaimStone);
        var told = new List<(string Who, Notice Notice)>();
        realm.Told += (t, notice) => told.Add((t.Name, notice));

        // Only whoever leads the team can send anyone away.
        realm.PartWith(birch, "cedar");
        Assert.Equal(4, birch.Journey.Team.Count);
        realm.PartWith(ash, "birch");
        Assert.Equal((1, 98), (birch.Journey.Has(Tile.ClaimStone), realm.Claims.StrongholdOf("cedar")!.Wide - 1));
        Assert.NotEqual(Tile.ClaimStone, realm.Lands.At(Any.Middle, 501)[Row]);
        Assert.Equal(Tile.ClaimStone, realm.Lands.At(Any.Middle, 502)[Row]);
        Assert.Contains(("birch", new Notice(NoticeKind.TeamOver, "ash")), told);
        Assert.Contains(("cedar", new Notice(NoticeKind.TeamLeft, "birch", 1)), told);
        Assert.False(realm.Claims.MayBuild("birch", Any.Middle, 500));

        // A stone standing on its own stays where it is, and is theirs alone again.
        realm.PartWith(elm, "elm");
        Assert.NotNull(realm.Claims.Of("elm"));
        Assert.False(realm.Claims.MayBuild("ash", Any.Middle, 900));
        Assert.Contains(("elm", new Notice(NoticeKind.TeamOver)), told);

        // The one who began it can go too, and the last one left has what they had.
        realm.PartWith(ash, "ash");
        Assert.Empty(cedar.Journey.Team);
        Assert.Equal(48, realm.Claims.Of("cedar")!.East);
        Assert.Equal(49, realm.Claims.StrongholdOf("cedar")!.Wide);
    }

    [Fact]
    public void Teammates_cannot_hurt_each_other_and_wake_where_the_team_lives()
    {
        foreach (var isTeam in new[] { true, false })
        {
            var realm = Any.NewRealm(mode: Mode.Hardcore);
            var (ash, birch) = (Any.Enter(realm, "ash"), Any.Enter(realm, "birch"));
            if (isTeam) TeamUp(realm, ash, birch);
            for (var n = 0; n < 40; n++) realm.Act(ash, new Intent { Strike = new Spot(birch.Journey.Body.Column, (int)birch.Journey.Body.Waist) });
            Assert.Equal(isTeam, birch.Journey.Health == Character.UsualHealth);

            realm.Claims.Place("ash", Any.Middle, 700, Row);
            Assert.Equal(isTeam ? Any.Middle : Town.Dimension, birch.Journey.WakesAt.Id);
            realm.Claims.Place("birch", Any.Middle.Turn(Dial.Ore, 1), 9, Row);
            Assert.Equal(9, birch.Journey.WakesAt.X);
        }
    }

    [Fact]
    public void Everyone_in_a_team_is_told_when_their_chest_is_robbed()
    {
        var realm = Any.NewRealm(mode: Mode.Hardcore);
        var (ash, birch, thief) = (Any.Enter(realm, "ash"), Any.Enter(realm, "birch"), Any.Enter(realm, "thief"));
        TeamUp(realm, ash, birch);
        realm.Claims.Place("ash", Any.Middle, 10, 200);
        Wait(realm, ash, birch, thief);
        var robbed = new List<string>();
        realm.Told += (t, notice) => { if (notice.Kind == NoticeKind.Robbed) robbed.Add(t.Name); };
        foreach (var (who, x) in new[] { (birch, 2), (thief, 3) })
        {
            var spot = new Spot(x, realm.Lands.At(Any.Middle, x).Surface - 1);
            realm.Lands.Change(Any.Middle, x, spot.Row, Tile.Chest);
            realm.Chests.At(Any.Middle, x, spot.Row, Tile.Chest).Add(Tile.Gold, 3);
            for (var n = 0; n < 60 * 30 && who.Journey.TileAt(x, spot.Row) == Tile.Chest; n++) realm.Act(who, new Intent { Dig = spot });
            Assert.Equal(3, who.Journey.Pack[Tile.Gold]);
            Assert.Equal(who == birch ? [] : ["ash", "birch"], robbed.Order());
        }
    }

    [Fact]
    public void A_team_is_known_by_everyone_in_it_and_comes_back_with_the_world()
    {
        var realm = Any.NewRealm();
        var people = new[] { "ash", "birch", "cedar", "elm" }.Select(n => Any.Enter(realm, n)).ToArray();
        TeamUp(realm, people[1], people[0]);
        realm.TeamUp(people[2], "birch");
        Assert.Equal([new("birch", Bond.Teammate, true, true), new("ash", Bond.You, true, true), new("cedar", Bond.Stranger, true, false), new("elm", Bond.Stranger, true, false)], realm.Company(people[0]));
        Assert.Equal(Bond.AskedYou, realm.Company(people[1])[2].Bond);
        Assert.Equal([new("cedar", Bond.You, true, false), new("ash", Bond.Stranger, true, true), new("birch", Bond.AskedByYou, true, true), new("elm", Bond.Stranger, true, false)], realm.Company(people[2]));
        realm.Claims.Place("ash", Any.Middle, 500, Row);
        realm.Claims.Place("birch", Any.Middle, 501, Row);
        // Someone who did nothing but join a team is remembered, or their place in it would be anyone's.
        realm.TeamUp(people[1], "cedar");
        realm.Leave(people[2]);
        Assert.False(realm.Company(people[0])[2].IsHere);
        Assert.Equal(Entry.NameTaken, realm.Join("a thief", "CEDAR", false, out _));

        var back = Again(realm);
        Assert.Equal(["birch", "ash", "cedar"], back.Claims.Teams.Of("ash"));
        Assert.Equal(Describe(realm.Claims), Describe(back.Claims));
        // Under a new name they are still in it, and their stone still stands with the others.
        Assert.Equal(Entry.Welcome, back.Join("key of ash", "Aspen", false, out var aspen));
        Assert.Equal(["birch", "Aspen", "cedar"], aspen!.Journey.Team);
        Assert.Equal(["Aspen", "birch"], back.Claims.StrongholdOf("birch")!.Claims.Select(c => c.Holder));
        Assert.True(back.Claims.MayBuild("Aspen", Any.Middle, 510));
        Assert.False(back.Claims.MayBuild("ash", Any.Middle, 510));
    }

    [Fact]
    public void A_save_where_strangers_hold_one_stronghold_is_refused()
    {
        foreach (var areTogether in new[] { true, false })
        {
            var realm = Any.NewRealm();
            TeamUp(realm, Any.Enter(realm, "ash"), Any.Enter(realm, "birch"));
            realm.Claims.Place("ash", Any.Middle, 500, Row);
            realm.Claims.Place("birch", Any.Middle, 501, Row);
            if (!areTogether) realm.Claims.Teams.Leave("birch");
            if (areTogether) Again(realm);
            else Assert.Throws<InvalidDataException>(() => Again(realm));
        }
        Assert.Null(Stronghold.From([]));
        Assert.Null(Stronghold.From([new("ash", Any.Middle, 5, Row, 24, 24), new("ash", Any.Middle, 6, Row, 0, 48)]));
        Assert.Null(Stronghold.From([new("ash", Any.Middle, 5, Row, 24, 24), new("birch", Any.Middle, 50, Row, 0, 48)]));
        Assert.Null(Stronghold.From([new("ash", Any.Middle, 5, Row, 24, int.MaxValue)]));
        Assert.NotNull(Stronghold.From([new("ash", Any.Middle, 5, Row, 24, 24), new("birch", Any.Middle, 6, Row, 0, 48)]));
    }

    private static void Join(TeamBook teams, string one, string other)
    {
        teams.Ask(one, other);
        Assert.Equal(TeamOutcome.Joined, teams.Ask(other, one));
    }

    private static void TeamUp(Realm realm, Traveller one, Traveller other)
    {
        realm.TeamUp(one, other.Name);
        realm.TeamUp(other, one.Name);
        Assert.True(realm.Claims.Teams.AreTogether(one.Name, other.Name));
    }

    /// <summary>A book of claims in which the first so many names are a team.</summary>
    private static ClaimBook Together(int count)
    {
        var claims = new ClaimBook();
        foreach (var name in Names[1..Math.Max(1, count)]) Join(claims.Teams, Names[0], name);
        return claims;
    }

    private static void Wait(Realm realm, params Traveller[] all)
    {
        for (var n = 0; n < 60; n++) foreach (var t in all) realm.Act(t, new Intent());
    }

    private static HashSet<int> Columns(Stronghold land) => [.. Enumerable.Range(0, Land.Width).Where(land.Covers)];

    private static string[] Describe(ClaimBook claims) => [.. claims.Strongholds.Select(l => $"{l.First} {l.Wide} {string.Join(',', l.Claims)}").Order(), .. claims.Teams.All.Select(t => string.Join(',', t)).Order()];

    private static Realm Again(Realm realm)
    {
        var to = new MemoryStream();
        SavedRealm.Write(to, realm);
        to.Position = 0;
        return SavedRealm.Read(to);
    }
}
