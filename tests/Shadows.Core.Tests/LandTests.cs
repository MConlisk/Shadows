using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Xunit.Abstractions;

namespace Shadows.Core.Tests;

public class LandTests(ITestOutputHelper output)
{
    /// <summary>How many squares the surface moves between two dimensions, on average round the whole ring.</summary>
    private static double Difference(DimensionId a, DimensionId b)
    {
        var (sa, sb) = (Any.Land.Survey(a), Any.Land.Survey(b));
        return Enumerable.Range(0, Land.Width / 16).Average(n => Math.Abs(Any.Land.GroundRow(sa, n * 16) - Any.Land.GroundRow(sb, n * 16)));
    }

    /// <summary>A dimension a given number of random clicks away.</summary>
    private static DimensionId Stray(DimensionId from, int clicks, Random random)
    {
        var id = from;
        while (from.ClicksTo(id) < clicks)
        {
            var next = id.Turn((Dial)random.Next(DimensionId.Dials), random.Next(2) * 2 - 1);
            if (from.ClicksTo(next) > from.ClicksTo(id)) id = next;
        }
        return id;
    }

    /// <summary>
    /// If this fails, the same combination now gives different land, and every stronghold ever built is sitting in the
    /// wrong hill. If you meant that, raise Land.Version and put the new number here. If a different kind of processor
    /// is what made it fail, something in the generator isn't rounding the same everywhere.
    /// </summary>
    [Theory]
    [InlineData("3E42-1351-0644", "0151B5D359D17417")]
    [InlineData("0F3A-C5F9-B2E8", "06FB4255ABE8F79D")]
    public void The_same_combination_is_the_same_land_everywhere_forever(string combination, string expected)
    {
        var survey = Any.Land.Survey(DimensionId.Parse(combination));
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        for (var x = 0; x < Land.Width; x += 61) hash.AppendData(MemoryMarshal.AsBytes(Any.Land.Raise(survey, x).Raw));
        Assert.Equal(expected, Convert.ToHexString(hash.GetHashAndReset())[..16]);
    }

    [Fact]
    public void One_click_is_a_slight_change()
    {
        var differences = new System.Collections.Concurrent.ConcurrentBag<double>();
        Gen.Select(Any.Id, Any.Dial).Sample((id, dial) => differences.Add(Difference(id, Any.Click(id, dial))), iter: 400);
        output.WriteLine($"one click moves the ground {differences.Average():0.00} squares on average, {differences.Max():0.00} at most");
        Assert.InRange(differences.Average(), 0.2, 2.5);
        Assert.InRange(differences.Max(), 0, 9);
    }

    /// <summary>An average hides cliffs. This looks at every column, because someone one click away stands on one column.</summary>
    [Fact]
    public void One_click_never_leaves_your_neighbour_in_mid_air()
    {
        var moves = Gen.Select(Any.Id, Any.Dial).Array[2000].Single().AsParallel().SelectMany(p =>
        {
            var (a, b) = (Any.Land.Survey(p.Item1), Any.Land.Survey(Any.Click(p.Item1, p.Item2)));
            return Enumerable.Range(0, 64).Select(n => Math.Abs(Any.Land.GroundRow(a, n * 64) - Any.Land.GroundRow(b, n * 64))).ToArray();
        }).Order().ToArray();
        output.WriteLine($"one click: half of columns move under {moves[moves.Length / 2]:0.0}, 99 in 100 under {moves[moves.Length * 99 / 100]:0.0}, the worst {moves[^1]:0.0}");
        Assert.True(moves[moves.Length * 99 / 100] < 5.5);
        // The worst single column of many thousands moved 14.6, so this is a cliff that isn't there today.
        Assert.True(moves[^1] < 20);
    }

    /// <summary>A dial joins up with itself, but the two ways round it are different country.</summary>
    [Fact]
    public void The_two_ways_round_a_dial_are_never_the_same_land()
    {
        foreach (var dial in new[] { Dial.Light, Dial.Grass, Dial.Hills, Dial.Stone })
            for (var clicks = 2; clicks < DimensionId.HalfWay; clicks++)
                Assert.True(Difference(Any.Middle.With(dial, clicks), Any.Middle.With(dial, DimensionId.Notches - clicks)) > 0.05, $"{dial} at {clicks} and at {DimensionId.Notches - clicks}");
    }

    [Fact]
    public void The_further_you_walk_through_shadow_the_stranger_the_ground()
    {
        var random = new Random(7);
        var starts = Any.Id.Array[240].Single();
        var by = new[] { 1, 4, 12, 40 }.Select(clicks => starts.Average(id => Difference(id, Stray(id, Math.Min(clicks, 40), random)))).ToArray();
        output.WriteLine(string.Join(", ", by.Select(d => $"{d:0.0}")));
        for (var n = 1; n < by.Length; n++) Assert.True(by[n] > by[n - 1] * 1.3, $"step {n}: {by[n - 1]:0.0} then {by[n]:0.0}");
        Assert.True(by[^1] > by[0] * 8);
    }

    [Fact]
    public void Every_dial_changes_something_you_could_notice()
    {
        // Light, Grass and Stone are colours, which are the client's business; the rest must move squares.
        foreach (var dial in Enum.GetValues<Dial>())
        {
            var (low, high) = (Any.Land.Survey(Any.Middle.With(dial, 0)), Any.Land.Survey(Any.Middle.With(dial, DimensionId.HalfWay)));
            var changed = Enumerable.Range(0, 40).Sum(n =>
            {
                var (a, b) = (Any.Land.Raise(low, n * 100), Any.Land.Raise(high, n * 100));
                return Enumerable.Range(0, Column.Height).Count(row => a[row] != b[row]);
            });
            Assert.True(changed > 40 * 20, $"{dial} changed only {changed} squares");
        }
    }

    [Fact]
    public void Every_dimension_is_somewhere_you_could_live() =>
        Gen.Select(Any.Id, Gen.Int[0, Land.Width - 1]).Sample((id, x) =>
        {
            var c = Any.Land.Raise(Any.Land.Survey(id), x);
            Assert.InRange(c.Surface, 100, 700);
            Assert.Equal(c.Surface, Any.Land.SurfaceRow(Any.Land.Survey(id), x));
            Assert.True(c[c.Surface].IsSolid() || c[c.Surface] == Tile.Air, "the surface is ground, or the mouth of a cave");
            Assert.False(c[c.Surface - 1].IsSolid());
            Assert.Equal(Tile.Bedrock, c[Column.Height - 1]);
            Assert.Equal(Tile.Air, c[0]);
        }, iter: 1500);

    [Fact]
    public void A_dimension_joins_up_with_itself() =>
        Any.Id.Sample(id =>
        {
            var s = Any.Land.Survey(id);
            var seam = Math.Abs(Any.Land.GroundRow(s, Land.Width - 1) - Any.Land.GroundRow(s, 0));
            return seam < 6 && Any.Land.Raise(s, -1).Raw.SequenceEqual(Any.Land.Raise(s, Land.Width - 1).Raw);
        });

    [Fact]
    public void Caves_are_big_enough_to_walk_through()
    {
        const int wide = 512;
        var (hollow, roomy) = (0, 0);
        foreach (var id in new[] { Any.Middle, DimensionId.Parse("3331-4654-C468"), DimensionId.Parse("BB95-BA8F-598B") })
        {
            var s = Any.Land.Survey(id);
            var columns = Enumerable.Range(0, wide).AsParallel().AsOrdered().Select(x => Any.Land.Raise(s, x)).ToArray();
            for (var x = 2; x < wide - 2; x++)
                for (var row = columns[x].Surface + 12; row < Column.Height - 8; row++)
                {
                    if (columns[x][row] != Tile.Air) continue;
                    hollow++;
                    if (Fits(columns, x, row)) roomy++;
                }
        }
        output.WriteLine($"{hollow} hollow squares, {100.0 * roomy / hollow:0}% roomy");
        Assert.True(hollow > 3 * wide * 30, $"only {hollow} hollow squares");
        Assert.True(roomy > hollow * 0.75, $"{roomy} of {hollow}");

        // Some way of standing here, two wide and three tall, that covers this square.
        static bool Fits(Column[] c, int x, int row)
        {
            for (var left = x - 1; left <= x; left++)
                for (var top = row - 2; top <= row; top++)
                    if (Enumerable.Range(0, 6).All(n => c[left + n % 2][top + n / 2] is Tile.Air or Tile.Water)) return true;
            return false;
        }
    }

    [Fact]
    public void Rarer_metal_lies_deeper()
    {
        var s = Any.Land.Survey(Any.Middle);
        var depths = Enumerable.Range(0, 400).AsParallel().SelectMany(n =>
        {
            var c = Any.Land.Raise(s, n * 10);
            return Enumerable.Range(c.Surface, Column.Height - c.Surface).Where(r => c[r].IsOre()).Select(r => (Ore: c[r], Depth: r - c.Surface)).ToArray();
        }).GroupBy(o => o.Ore).ToDictionary(g => g.Key, g => g.Average(o => o.Depth));
        Assert.True(depths[Tile.Copper] < depths[Tile.Iron]);
        Assert.True(depths[Tile.Iron] < depths[Tile.Silver]);
        Assert.True(depths[Tile.Silver] < depths[Tile.Gold]);
    }
}
