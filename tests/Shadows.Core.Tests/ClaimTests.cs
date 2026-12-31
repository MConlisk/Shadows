using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

public class ClaimTests
{
    private const double Tick = 1 / 60.0;

    [Fact]
    public void Everyone_has_exactly_one_stone_standing_or_in_hand()
    {
        var claims = new ClaimBook();
        Assert.Equal(ClaimOutcome.Granted, claims.Place("ash", Any.Middle, 500, 300));
        Assert.Equal(ClaimOutcome.StoneInUse, claims.Place("ash", Any.Middle, 900, 300));
        Assert.True(claims.Remove("ash"));
        Assert.False(claims.Remove("ash"));
        Assert.Equal(ClaimOutcome.Granted, claims.Place("ash", Any.Middle, 900, 300));
        Assert.Single(claims.All);
    }

    [Fact]
    public void A_dimension_has_room_for_many_but_no_two_claims_overlap() =>
        Gen.Select(Gen.Int[0, Land.Width - 1], Gen.Int[0, 80]).Array[1, 40].Sample(tries =>
        {
            var claims = new ClaimBook();
            for (var n = 0; n < tries.Length; n++)
            {
                claims.Place($"p{n}", Any.Middle, tries[n].Item1, 300);
                if (tries[n].Item2 > 0) claims.Grow($"p{n / 2}", tries[n].Item2);
            }
            var owners = new Dictionary<int, string>();
            foreach (var claim in claims.All)
                for (var off = -claim.West; off <= claim.East; off++) Assert.True(owners.TryAdd(Land.Around(claim.X + off), claim.Holder), $"{claim} overlaps");
        }, iter: 200);

    [Fact]
    public void Land_grows_on_both_sides_and_stays_grown_when_the_stone_is_moved()
    {
        var claims = new ClaimBook();
        claims.Place("ash", Any.Middle, 500, 300);
        claims.Grow("ash", 10);
        Assert.Equal((34, 34), (claims.Of("ash")!.West, claims.Of("ash")!.East));
        claims.Remove("ash");
        claims.Place("ash", Any.Middle, 2000, 300);
        Assert.Equal(34, claims.Of("ash")!.West);
        Assert.Equal(ClaimOutcome.Granted, claims.Place("birch", Any.Middle, 2060, 300));
        claims.Grow("ash", 500);
        Assert.Equal((ClaimBook.LastReach, 35), (claims.Of("ash")!.West, claims.Of("ash")!.East));
        Assert.Equal(ClaimOutcome.TooClose, claims.Place("cedar", Any.Middle, 1900, 300));
    }

    [Fact]
    public void Shadow_never_cuts_a_claim_in_two_however_you_walk() =>
        Gen.Select(Gen.Int[-150, 150].Array[1, 4], Gen.Select(Gen.Int[-70, 70], Gen.Int[0, 2], Gen.Int[-1, 1]).Array[1, 60]).Sample((stones, moves) =>
        {
            var claims = new ClaimBook();
            for (var n = 0; n < stones.Length; n++) claims.Place($"p{n}", Any.Middle.Turn(Dial.Grass, n % 3), stones[n], 300);
            var curtain = new Curtain(Any.Middle, 0, claims);
            var at = 0;
            foreach (var (by, dial, way) in moves)
                for (var left = Math.Abs(by); left > 0; left--)
                {
                    at += Math.Sign(by);
                    curtain.Follow(at, way == 0 ? null : dial == 0 ? Dial.Light : Dial.Grass);
                    for (var x = at - Curtain.Reach; x < at + Curtain.Reach; x++)
                        Assert.False(claims.Cuts(curtain.At(x), x, curtain.At(x + 1), x + 1), $"cut between {x} and {x + 1}, standing at {at}");
                }
        }, iter: 300);

    /// <summary>
    /// The trick a claim is there to stop: walk through the wall's echo next door, where nobody is guarding it, then
    /// turn the dial back and be standing in the vault.
    /// </summary>
    [Fact]
    public void A_raider_cannot_step_round_a_wall_through_the_dimension_next_door()
    {
        bool Inside(bool claimed)
        {
            var claims = new ClaimBook();
            if (claimed) claims.Place("birch", Any.Middle, 100, 300);
            var next = Any.Middle.Turn(Dial.Grass, -1);
            // Close enough that the claim's near half is already in sight, and settled, before the dial is touched.
            var curtain = new Curtain(next, 40, claims);
            var x = 40;
            while (curtain.Heading != Any.Middle) curtain.Follow(--x, Dial.Grass);
            // In at the front door, in the wrong dimension, and on until the dimension underfoot changes.
            while (curtain.At(x) == next && x < 300) curtain.Follow(++x, null);
            return x is > 76 and < 124;
        }
        Assert.True(Inside(claimed: false), "without a claim the trick works");
        Assert.False(Inside(claimed: true), "with a claim it doesn't");
    }

    [Fact]
    public void Once_you_are_in_sight_of_one_dimension_a_claim_is_no_obstacle_to_walking_in()
    {
        var claims = new ClaimBook();
        claims.Place("birch", Any.Middle, 300, 300);
        var curtain = new Curtain(Any.Middle.Turn(Dial.Grass, 1), 0, claims);
        var x = 0;
        while (curtain.Heading != Any.Middle) curtain.Follow(++x, Dial.Grass);
        while (x < 300) curtain.Follow(++x, null);
        Assert.Equal(Any.Middle, curtain.At(300));
    }

    [Fact]
    public void A_raider_can_break_in_slowly_but_never_build()
    {
        var (journey, _, claims, lands) = Any.NewJourney(x: 40);
        claims.Mode = Mode.Hardcore;
        claims.Place("birch", Any.Middle, 45, 200);
        journey.Pack.Add(Tile.Stone, 5);
        Settle(journey);
        var spot = new Spot(journey.Body.Column + 2, journey.ColumnAt(journey.Body.Column + 2).Surface);
        Assert.True(journey.CanDig(spot));
        Assert.False(journey.CanPlace(spot with { Row = spot.Row - 1 }, Tile.Stone));
        var tile = lands.At(Any.Middle, spot.X)[spot.Row];
        var alone = tile.DigTime()!.Value * Tools.Toil(tile, journey.Pack, journey.Character);
        Assert.Equal(alone * ClaimBook.SiegeSlowness, journey.DigTime(spot), 3);
        var ticks = 0;
        while (journey.TileAt(spot.X, spot.Row).IsSolid() && ++ticks < 600) journey.Step(new Intent { Dig = spot }, Tick);
        Assert.InRange(ticks * Tick, alone * ClaimBook.SiegeSlowness - 0.05, alone * ClaimBook.SiegeSlowness + 0.05);
    }

    [Fact]
    public void A_broken_stone_goes_home_to_its_owner_and_not_to_the_raider()
    {
        var (birch, _, claims, lands) = Any.NewJourney(x: 40, name: "birch");
        Settle(birch);
        var spot = new Spot(43, birch.ColumnAt(43).Surface - 1);
        birch.Step(new Intent { Place = spot, Holding = Tile.ClaimStone }, Tick);
        Assert.Equal(ClaimOutcome.Granted, birch.Claimed);
        Assert.Equal(Tile.ClaimStone, birch.TileAt(spot.X, spot.Row));
        Assert.Equal(0, birch.Has(Tile.ClaimStone));
        birch.Step(new Intent { Place = spot with { X = 44 }, Holding = Tile.ClaimStone }, Tick);
        Assert.Equal(ClaimOutcome.StoneInUse, birch.Claimed);

        claims.Mode = Mode.Hardcore;
        var ash = new Journey("ash", lands, claims, Any.Middle, 41);
        ash.Pack.Add(new Item(Gear.Pick, Grade.Wood));
        Settle(ash);
        var ticks = 0;
        while (claims.Of("birch") is not null && ++ticks < 60 * 40) ash.Step(new Intent { Dig = spot }, Tick);
        Assert.InRange(ticks * Tick, 15, 20);
        Assert.Equal(1, birch.Has(Tile.ClaimStone));
        Assert.Equal(1, ash.Has(Tile.ClaimStone));
        Assert.Equal([new Item(Gear.Pick, Grade.Wood)], ash.Pack.Counts.Keys);
        Assert.Equal(Tile.Air, ash.TileAt(spot.X, spot.Row));
        Assert.Null(ash.Ground);
    }

    [Fact]
    public void You_cannot_claim_a_place_you_are_only_passing_through()
    {
        var (journey, _, claims, _) = Any.NewJourney();
        for (var n = 0; n < 400 && journey.Curtain.IsWhole; n++) journey.Step(new Intent { Walk = 1, Jump = n % 40 < 12, Turning = Dial.Grass }, Tick);
        for (var n = 0; n < 60 && journey.Claimed is null; n++)
        {
            var x = journey.Body.Column + 3;
            journey.Step(new Intent { Place = new Spot(x, journey.ColumnAt(x).Surface - 1), Holding = Tile.ClaimStone }, Tick);
        }
        Assert.Equal(ClaimOutcome.InShadow, journey.Claimed);
        Assert.Empty(claims.All);
    }

    [Fact]
    public void Nobody_elses_echo_appears_on_claimed_land()
    {
        var (edits, claims) = (new EditBook(), new ClaimBook());
        var lands = new Lands(Any.Wilds, edits, claims);
        var next = Any.Middle.Turn(Dial.Grass, 1);
        var x = House.LevelGround(lands, Any.Middle);
        House.Build(lands, Any.Middle, x);
        bool Wooden() => Enumerable.Range(x, House.Wide).Any(c => lands.At(next, c).Raw.Contains(Tile.Wood));
        Assert.True(Wooden());
        claims.Place("birch", next, x + 11, 300);
        Assert.False(Wooden());
        claims.Remove("birch");
        Assert.True(Wooden());
    }

    [Fact]
    public void A_keep_under_the_bottom_fold_does_not_bar_or_hem_surface_claims_above_it()
    {
        var keep = Any.Under(SiteKind.DemonFortress, 1)[0];
        var realm = Any.NewRealm(keep.Dimension, 0);
        var claims = realm.Claims;
        // A stone right above it at the surface is not barred by it, and can grow across its columns.
        Assert.Equal(ClaimOutcome.Granted, claims.Place("ash", keep.Dimension, keep.Middle, 300));
        claims.Grow("ash", 200);
        var land = claims.StrongholdOf("ash")!;
        Assert.Contains(Enumerable.Range(keep.First, keep.Wide), x => land.Covers(x));
        // A stone just outside it at the surface is not hemmed by it either.
        var other = Any.NewRealm(keep.Dimension, 0);
        Assert.Equal(ClaimOutcome.Granted, other.Claims.Place("birch", keep.Dimension, Land.Around(keep.First - 2), 300));
        // At its own depth it still bars claims.
        Assert.True(claims.Remove("ash"));
        Assert.Equal(ClaimOutcome.Ruined, claims.Place("ash", keep.Dimension, keep.Middle, keep.Level - 1));
    }

    private static void Settle(Journey journey)
    {
        for (var n = 0; n < 60; n++) journey.Step(new Intent(), Tick);
    }
}
