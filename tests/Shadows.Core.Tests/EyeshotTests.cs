using CsCheck;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

public class EyeshotTests
{
    /// <summary>Looks at a plan from where the @ is: # stops the eye. Whatever can't be seen comes back blank.</summary>
    private static string[] See(params string[] plan)
    {
        var (wide, tall) = (plan[0].Length, plan.Length);
        var row = Array.FindIndex(plan, r => r.Contains('@'));
        var eyes = new Eyeshot();
        eyes.Look(plan[row].IndexOf('@') + 0.5, row + 0.5, 0, 0, wide, tall, [.. plan.SelectMany(r => r).Select(c => c == '#')]);
        return [.. plan.Select((r, y) => string.Concat(r.Select((c, x) => eyes[x, y] > 0 ? c : ' ')))];
    }

    [Fact]
    public void From_inside_a_room_there_is_the_room_and_its_walls_and_no_more() => Assert.Equal(
        [
            "            ",
            " ########   ",
            " #......#   ",
            " #.@....#   ",
            " #......#   ",
            " ########   ",
            "            ",
        ], See(
            "............",
            ".#########..",
            ".#......##..",
            ".#.@....##..",
            ".#......##..",
            ".#########..",
            "............"));

    [Fact]
    public void A_passage_that_turns_away_shows_only_where_it_begins() => Assert.Equal(
        [
            "########### ",
            "#.@.......# ",
            "####### ..# ",
            "          # ",
            "            ",
            "            ",
        ], See(
            "############",
            "#.@.......##",
            "#######...##",
            "#######...##",
            "#######...##",
            "#######...##"));

    [Fact]
    public void Behind_a_hill_is_only_what_stands_higher_than_the_line_over_its_top()
    {
        var seen = See(
            "....................",
            "....................",
            "..@.....#...........",
            "........##..........",
            "........##..........",
            "####################",
            "##.....#############");
        Assert.Equal("....................", seen[0]);
        // The top of it is as high as the eyes, so what is level with it on the far side is hidden, and so is the ground there.
        Assert.Equal("..@.....#           ", seen[2]);
        Assert.Equal("........#           ", seen[4]);
        Assert.Equal("#########           ", seen[5]);
        // Nobody can tell that there is a cave underfoot.
        Assert.Equal("                    ", seen[6]);
    }

    /// <summary>The same worked out another way: every line that would have to be clear, against every dark square there is.</summary>
    [Fact]
    public void Whatever_stands_in_the_way_exactly_what_a_line_reaches_is_seen()
    {
        const int wide = 11, tall = 8, left = -4, top = 300;
        var part = 0;
        Gen.Select(Gen.Int[0, 99].Array[wide * tall], Gen.Int[5, 45], Gen.Double[left, left + wide - 0.01], Gen.Double[top, top + tall - 0.01]).Sample((rolls, crowded, x, row) =>
        {
            // Off any line that would go exactly between two squares, where either answer would do.
            (x, row) = (x + Math.Sqrt(2) / 1000, row + Math.Sqrt(3) / 1000);
            bool[] dark = [.. rolls.Select(r => r < crowded)];
            var eyes = new Eyeshot();
            // Whatever was seen before makes no difference.
            eyes.Look(left + 0.5, row, left, top, wide, tall, new bool[wide * tall]);
            eyes.Look(x, row, left, top, wide, tall, dark);
            var walls = (from n in Enumerable.Range(0, dark.Length) let at = (X: left + n % wide, Row: top + n / wide) where dark[n] && at != ((int)Math.Floor(x), (int)Math.Floor(row)) select at).ToArray();
            for (var n = 0; n < dark.Length; n++)
            {
                var (sx, sy) = (left + n % wide, top + n / wide);
                if (!dark[n])
                {
                    var clear = (from dx in new[] { 0.15, 0.85 } from dy in new[] { 0.15, 0.85 } where !walls.Any(w => Crosses(x, row, sx + dx, sy + dy, w.X, w.Row)) select 1).Count();
                    Assert.Equal(clear / 4f, eyes[sx, sy]);
                    if (clear is > 0 and < 4) part++;
                    continue;
                }
                var most = 0f;
                for (var y = sy - 1; y <= sy + 1; y++) for (var c = sx - 1; c <= sx + 1; c++) if (c >= left && c < left + wide && y >= top && y < top + tall && !dark[(y - top) * wide + c - left]) most = Math.Max(most, eyes[c, y]);
                Assert.Equal(most, eyes[sx, sy]);
            }
            Assert.Equal((0f, 0f, 0f), (eyes[left - 1, top], eyes[left + wide, top + 1], eyes[left, top + tall]));
        }, iter: 2000, threads: 1);
        Assert.True(part > 500);

        // Whether a line has any of its length inside a square.
        static bool Crosses(double x0, double y0, double x1, double y1, int x, int row)
        {
            var (from, to) = (0.0, 1.0);
            foreach (var (start, way, low) in new[] { (x0, x1 - x0, x), (y0, y1 - y0, row) })
            {
                var (a, b) = ((low - start) / way, (low + 1 - start) / way);
                (from, to) = (Math.Max(from, Math.Min(a, b)), Math.Min(to, Math.Max(a, b)));
            }
            return to - from > 1e-12;
        }
    }

    [Theory]
    [InlineData(-0.1, 2)]
    [InlineData(4.1, 2)]
    [InlineData(2, -0.1)]
    [InlineData(2, 4.1)]
    public void Eyes_that_are_somewhere_else_see_nothing(double x, double row)
    {
        var eyes = new Eyeshot();
        eyes.Look(2, 2, 0, 0, 4, 4, new bool[16]);
        Assert.All(Enumerable.Range(0, 16), n => Assert.Equal(1, eyes[n % 4, n / 4]));
        eyes.Look(x, row, 0, 0, 4, 4, new bool[16]);
        Assert.All(Enumerable.Range(0, 16), n => Assert.Equal(0, eyes[n % 4, n / 4]));
        Assert.Throws<ArgumentOutOfRangeException>(() => eyes.Look(2, 2, 0, 0, 4, 4, new bool[15]));
    }

    [Fact]
    public void Glass_and_what_stands_in_a_room_can_be_seen_past()
    {
        Assert.All(new[] { Tile.Air, Tile.Water, Tile.Glass, Tile.Lamp, Tile.Ladder, Tile.Trunk, Tile.Chest, Tile.WorkBench1 }, t => Assert.False(t.IsDark()));
        Assert.All(new[] { Tile.Stone, Tile.Wood, Tile.Door, Tile.Platform, Tile.ClaimStone, Tile.Crystal }, t => Assert.True(t.IsDark()));
        // Nobody's eyes are above a ceiling they fit under, or below the top of what they can step over.
        var body = new Body(0, 300);
        Assert.InRange(body.Eyes, 300 - Build.Person.Height + 0.1, 298);
    }
}
