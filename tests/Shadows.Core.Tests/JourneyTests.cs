using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Xunit.Abstractions;

namespace Shadows.Core.Tests;

public class JourneyTests(ITestOutputHelper output)
{
    private const double Tick = 1 / 60.0;

    [Fact]
    public void Nothing_changes_while_you_look_at_it() =>
        Gen.Select(Any.Id, Gen.Select(Gen.Int[-40, 40], Any.Dial, Gen.Int[-1, 1]).Array[1, 40]).Sample((id, moves) =>
        {
            var curtain = new Curtain(id, 0, new ClaimBook());
            var at = 0;
            foreach (var (by, dial, way) in moves)
            {
                var before = Enumerable.Range(at - Curtain.Reach, 2 * Curtain.Reach + 1).ToDictionary(x => x, curtain.At);
                var target = at + by;
                while (at != target)
                {
                    at += Math.Sign(target - at);
                    curtain.Follow(at, way == 0 ? null : dial);
                    foreach (var x in before.Keys.Where(x => Math.Abs(x - at) > Curtain.Reach).ToList()) before.Remove(x);
                    foreach (var (x, was) in before) Assert.Equal(was, curtain.At(x));
                }
            }
        });

    [Fact]
    public void Walking_with_no_dial_held_never_leaves_the_dimension()
    {
        var (journey, _, _, _) = Any.NewJourney();
        for (var n = 0; n < 60 * 60; n++)
        {
            journey.Step(new Intent { Walk = 1, Run = true, Jump = n % 40 < 12 }, Tick);
            Assert.True(journey.Curtain.IsWhole);
        }
        Assert.Equal(Any.Middle, journey.Here);
        Assert.True(journey.Body.X > 200, $"only reached {journey.Body.X:0}");
    }

    [Fact]
    public void Lava_burns_whoever_is_in_it()
    {
        var (journey, _, _, lands) = Any.NewJourney(Any.Middle, 0);
        var x = journey.Body.Column;
        var feet = (int)Math.Floor(journey.Body.Feet);
        for (var row = feet - 4; row <= feet + 2; row++) lands.Change(Any.Middle, x, row, Tile.Lava);
        var full = journey.Health;
        for (var n = 0; n < 60; n++)
        {
            journey.Step(new Intent(), Tick);
            Assert.True(journey.Body.Swimming, $"nobody swims in lava at {journey.Body.Feet:0.0}, column {journey.Body.Column}");
        }
        Assert.InRange(full - journey.Health, Journey.Scald * 0.6, Journey.Scald * 1.2);
    }

    [Fact]
    public void Holding_a_dial_while_standing_still_does_nothing()
    {
        var (journey, _, _, _) = Any.NewJourney();
        for (var n = 0; n < 600; n++) journey.Step(new Intent { Turning = Dial.Grass }, Tick);
        Assert.Equal(Any.Middle, journey.Curtain.Heading);
    }

    [Fact]
    public void Pacing_on_the_spot_does_nothing()
    {
        var curtain = new Curtain(Any.Middle, 0, new ClaimBook());
        for (var n = 0; n < 500; n++) curtain.Follow(n % 2 * 5, Dial.Grass);
        Assert.Equal(Any.Middle, curtain.Heading);
    }

    /// <summary>The owner's rule: walk to the right and the dial goes counterclockwise, walk to the left and it goes clockwise.</summary>
    [Fact]
    public void Walking_right_turns_a_dial_counterclockwise_and_walking_left_turns_it_clockwise() =>
        Gen.Select(Any.Id, Any.Dial, Gen.Int[1, 40]).Sample((id, dial, clicks) =>
        {
            var (right, left) = (new Curtain(id, 0, new ClaimBook()), new Curtain(id, 0, new ClaimBook()));
            right.Follow(clicks * Curtain.ColumnsPerClick, dial);
            left.Follow(-clicks * Curtain.ColumnsPerClick, dial);
            Assert.Equal((id.Turn(dial, -clicks), id.Turn(dial, clicks)), (right.Heading, left.Heading));
        });

    [Fact]
    public void Walking_back_the_way_you_came_takes_you_back_to_where_you_were() =>
        Gen.Select(Any.Id, Any.Dial, Gen.Int[-300, 300].Array[1, 12]).Sample((id, dial, turns) =>
        {
            var curtain = new Curtain(id, 0, new ClaimBook());
            foreach (var x in turns) curtain.Follow(x, dial);
            curtain.Follow(0, dial);
            Assert.Equal((id, 0f), (curtain.Heading, curtain.TowardNext));
        });

    [Fact]
    public void Taking_hold_of_another_dial_starts_it_from_its_own_notch()
    {
        var curtain = new Curtain(Any.Middle, 0, new ClaimBook());
        curtain.Follow(Curtain.ColumnsPerClick - 1, Dial.Grass);
        curtain.Follow(2 * Curtain.ColumnsPerClick - 2, Dial.Light);
        Assert.Equal(Any.Middle, curtain.Heading);
        curtain.Follow(2 * Curtain.ColumnsPerClick - 1, Dial.Light);
        Assert.Equal(Any.Middle.Turn(Dial.Light, -1), curtain.Heading);
    }

    [Fact]
    public void Any_combination_can_be_reached_by_walking_one_dial_at_a_time() =>
        Gen.Select(Any.Id, Any.Id).Sample((from, to) =>
        {
            var curtain = new Curtain(from, 0, new ClaimBook());
            var (x, steps) = (0, 0);
            foreach (var dial in Enum.GetValues<Dial>())
                for (; curtain.Heading.WayTo(to, dial) is not 0 and var way; steps++) curtain.Follow(x -= Math.Sign(way), dial);
            Assert.Equal(to, curtain.Heading);
            Assert.Equal(from.ClicksTo(to) * Curtain.ColumnsPerClick, steps);
            curtain.Follow(x + 2 * Curtain.Reach + 1, null);
            Assert.True(curtain.IsWhole);
        }, iter: 60);

    [Fact]
    public void You_can_walk_away_through_shadow_and_dial_your_way_home()
    {
        var (journey, _, _, _) = Any.NewJourney();
        var mark = new Spot(3, journey.ColumnAt(3).Surface);
        journey.Pack.Add(Tile.Wood);
        Assert.True(journey.CanPlace(mark with { Row = mark.Row - 1 }, Tile.Wood) || journey.TileAt(3, mark.Row - 1) != Tile.Air);
        journey.Step(new Intent { Place = mark with { Row = mark.Row - 1 }, Holding = Tile.Wood }, Tick);

        var away = Any.Middle.Turn(Dial.Hills, 3).Turn(Dial.Grass, -2).Turn(Dial.Soil, 1);
        var seconds = Travel(journey, away, 1);
        Assert.Equal(away, journey.Here);
        Assert.NotEqual(Tile.Wood, journey.TileAt(3, mark.Row - 1));

        seconds += Travel(journey, Any.Middle, -1);
        Assert.Equal(Any.Middle, journey.Here);
        Assert.Equal(Tile.Wood, journey.TileAt(3, mark.Row - 1));
        output.WriteLine($"six clicks out and six back took {seconds:0} s");
    }

    [Fact]
    public void Whatever_you_do_you_never_end_up_inside_the_ground() =>
        Gen.Select(Any.Id, Gen.Int[0, 100_000]).Sample((id, seed) =>
        {
            var random = new Random(seed);
            var (journey, _, _, _) = Any.NewJourney(id, random.Next(Land.Width));
            var want = new Intent();
            for (var n = 0; n < 900; n++)
            {
                if (n % 20 == 0)
                {
                    var spot = new Spot(journey.Body.Column + random.Next(-6, 7), (int)journey.Body.Feet + random.Next(-7, 4));
                    want = new Intent
                    {
                        Walk = random.Next(-1, 2),
                        Run = random.Next(2) == 0,
                        Jump = random.Next(3) == 0,
                        Turning = random.Next(2) == 0 ? (Dial)random.Next(12) : null,
                        Dig = random.Next(2) == 0 ? spot : null,
                        Place = random.Next(3) == 0 ? spot : null,
                        Holding = journey.Pack.Counts.Keys.FirstOrDefault(),
                    };
                }
                journey.Step(want, random.Next(2) == 0 ? Tick : Journey.LongestStep);
                var b = journey.Body;
                // On a ladder, and coming off one, somebody is side-on and takes up less room. There are some in ruins.
                var isByLadder = Enumerable.Range(b.Column - 2, 5).Any(x => Enumerable.Range((int)b.Feet - 6, 10).Any(row => journey.TileAt(x, row) == Tile.Ladder));
                var half = isByLadder ? 0.3 : Build.Person.HalfWidth;
                for (var x = (int)Math.Floor(b.X - half + 1e-4); x < b.X + half - 1e-4; x++)
                    for (var row = (int)Math.Floor(b.Feet - Build.Person.Height + 1e-4); row < b.Feet - 1e-4; row++)
                        Assert.False(journey.TileAt(x, row).IsSolid(), $"inside {journey.TileAt(x, row)} at {x},{row} after {n} steps");
            }
        }, iter: 60);

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void A_wall_that_comes_up_against_your_shoulder_moves_you_aside_and_not_up(int side)
    {
        var (journey, _, claims, lands) = Any.NewJourney();
        var x = Enumerable.Range(0, Land.Width).First(c => Enumerable.Range(c - 3, 7).All(n => lands.At(Any.Middle, n).Surface == lands.At(Any.Middle, c).Surface));
        journey = new Journey("ash", lands, claims, Any.Middle, x);
        Settle(journey);
        var feet = journey.Body.Feet;
        for (var row = (int)feet - 5; row < feet; row++) lands.Change(Any.Middle, x + side, row, Tile.Stone);
        journey.Step(new Intent(), Tick);
        Assert.Equal(feet, journey.Body.Feet, 3);
        Assert.Equal(side > 0 ? x + 1 - Build.Person.HalfWidth : x + Build.Person.HalfWidth, journey.Body.X, 3);
    }

    [Fact]
    public void Digging_takes_time_and_puts_the_square_in_your_pack()
    {
        var (journey, _, _, _) = Any.NewJourney();
        Settle(journey);
        var column = journey.ColumnAt(journey.Body.Column);
        var spot = new Spot(column.X, Enumerable.Range((int)Math.Round(journey.Body.Feet), 4).First(row => column[row].IsSolid()));
        var tile = journey.TileAt(spot.X, spot.Row);
        journey.Step(new Intent { Dig = spot }, Tick);
        Assert.Equal(tile, journey.TileAt(spot.X, spot.Row));
        Assert.InRange(journey.Digging!.Value.Share, 0.01, 0.5);
        for (var n = 0; n < 60 && journey.TileAt(spot.X, spot.Row) == tile; n++) journey.Step(new Intent { Dig = spot }, Tick);
        Assert.False(journey.TileAt(spot.X, spot.Row).IsSolid());
        Assert.Equal(1, journey.Pack[tile.Yield()]);

        journey.Step(new Intent { Dig = spot with { X = spot.X + 20 } }, Tick);
        Assert.Null(journey.Digging);
    }

    [Fact]
    public void Cutting_a_trunk_brings_the_tree_down()
    {
        var (_, _, _, lands) = Any.NewJourney();
        var x = Enumerable.Range(3, 2000).First(x => lands.At(Any.Middle, x) is var c && c[c.Surface - 1] == Tile.Trunk && c[c.Surface - 6] == Tile.Trunk);
        var (journey, _, _, _) = Any.NewJourney(x: x - 2);
        Settle(journey);
        var foot = new Spot(x, journey.ColumnAt(x).Surface - 1);
        var tall = Enumerable.Range(1, 20).TakeWhile(n => journey.TileAt(x, foot.Row + 1 - n) == Tile.Trunk).Count();
        for (var n = 0; n < 70; n++) journey.Step(new Intent { Dig = foot }, Tick);
        Assert.Equal(tall, journey.Pack[Tile.Wood]);
        Assert.Equal(Tile.Air, journey.TileAt(x, foot.Row - tall + 1));
    }

    [Fact]
    public void Nothing_can_be_placed_without_having_it_or_in_mid_air_or_out_of_reach_or_on_yourself()
    {
        var (journey, _, _, _) = Any.NewJourney();
        Settle(journey);
        var (x, feet) = (journey.Body.Column, (int)Math.Round(journey.Body.Feet));
        var beside = new Spot(x + 3, journey.ColumnAt(x + 3).Surface - 1);
        Assert.False(journey.CanPlace(beside, Tile.Stone));
        journey.Pack.Add(Tile.Stone, 5);
        Assert.True(journey.CanPlace(beside, Tile.Stone));
        Assert.False(journey.CanPlace(new Spot(x, feet - 1), Tile.Stone));
        Assert.False(journey.CanPlace(new Spot(x + 2, feet - 5), Tile.Stone));
        Assert.False(journey.CanPlace(new Spot(x + 30, journey.ColumnAt(x + 30).Surface - 1), Tile.Stone));
        Assert.False(journey.CanPlace(beside with { Row = beside.Row + 1 }, Tile.Stone));
    }

    [Fact]
    public void Strangers_are_seen_by_how_near_they_are_in_shadow()
    {
        var (journey, _, _, _) = Any.NewJourney();
        Sighting[] all = [.. Enumerable.Range(0, 7).Select(n => new Sighting(n, null, $"{n}", Any.Middle.Turn(Dial.Water, n), 5, 300, 1))];
        var seen = journey.InSight(all).ToDictionary(s => s.Who.Name, s => s.Clarity);
        Assert.Equal(["0", "1", "2", "3", "4"], seen.Keys.Order());
        Assert.Equal(1, seen["0"]);
        Assert.True(seen["1"] > seen["4"]);
    }

    private static void Settle(Journey journey)
    {
        for (var n = 0; n < 60; n++) journey.Step(new Intent(), Tick);
    }

    /// <summary>Plays like a person with only the keys: hold a dial, walk, hop when stuck, dig when still stuck.</summary>
    /// <param name="last">Which way to go on, once every dial is where it should be, until it is all round them.</param>
    private static double Travel(Journey journey, DimensionId to, int last)
    {
        var (stuck, was, ticks) = (0, journey.Body.X, 0);
        while (journey.Here != to || !journey.Curtain.IsWhole)
        {
            Assert.True(++ticks < 60 * 240, $"stuck at {journey.Body.X:0} heading for {to} with {journey.Curtain.Heading}");
            var heading = journey.Curtain.Heading;
            var dial = Enum.GetValues<Dial>().Cast<Dial?>().FirstOrDefault(d => heading[d!.Value] != to[d.Value]);
            var way = dial is { } turning ? -Math.Sign(heading.WayTo(to, turning)) : last;
            stuck = Math.Abs(journey.Body.X - was) < 0.02 ? stuck + 1 : 0;
            was = journey.Body.X;
            // Stairs: room overhead to rise into, then a step cut in the wall ahead.
            Spot? dig = null;
            if (stuck > 60)
            {
                var (body, feet) = (journey.Body, (int)Math.Ceiling(journey.Body.Feet));
                var ahead = (int)Math.Floor(body.X + way * 1.3);
                Spot[] stairs = [new(ahead - way, feet - 4), new(ahead - 2 * way, feet - 4), new(ahead, feet - 2), new(ahead, feet - 3), new(ahead, feet - 4)];
                dig = stairs.Where(s => journey.TileAt(s.X, s.Row).IsSolid()).Cast<Spot?>().FirstOrDefault(s => journey.CanDig(s!.Value));
            }
            journey.Step(new Intent
            {
                Walk = way, Run = true, Dig = dig, Jump = stuck is > 2 and < 60 || journey.Body.SpeedY < 0, Turning = dial,
            }, Tick);
        }
        return ticks * Tick;
    }
}
