using System.Buffers.Binary;
using CsCheck;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

public class RecollectionTests
{
    private static readonly DimensionId Here = Any.Middle, There = Any.Middle.Turn(Dial.Grass, 1);
    private static readonly Lands Wild = new(new Land(Realm.Universe), new EditBook(), new ClaimBook());

    /// <summary>How a square with something in it looks.</summary>
    private static Glimpse Of(Tile tile, Fitting fitting = default, bool isLit = false, bool isIndoors = false, int row = 600)
    {
        var column = new Column(Here, 0) { Surface = 500, TreeKind = Town.NoTree };
        column.Set(row, tile);
        column.Fit(row, fitting);
        column.SetIndoors(row, isIndoors);
        return Glimpse.Of(column, row, isLit);
    }

    [Fact]
    public void A_place_is_remembered_as_it_was_until_somebody_looks_again()
    {
        var realm = Any.NewRealm();
        var (lands, seen) = (realm.Lands, new Recollection());
        var (x, row) = (300, lands.At(Here, 300).Surface);
        Assert.Equal(default, seen[Here, x, row]);
        Assert.False(seen[Here, x, row].IsSeen);
        Look();
        Assert.Equal(lands.At(Here, x)[row], seen[Here, x, row].Tile);

        lands.Change(Here, x, row, Tile.Brick);
        Assert.NotEqual(Tile.Brick, seen[Here, x, row].Tile);
        Look();
        Assert.Equal(Tile.Brick, seen[Here, x, row].Tile);
        // Nothing is known of the square beside it, nor of the same one a click away.
        Assert.False(seen[Here, x + 1, row].IsSeen);
        Assert.False(seen[There, x, row].IsSeen);

        void Look() => seen.See(Here, x, row, Glimpse.Of(lands.At(Here, x), row, false));
    }

    [Fact]
    public void A_glimpse_holds_what_there_was_to_see()
    {
        var plain = Of(Tile.Air, row: 400);
        Assert.Equal((Tile.Air, true, false, false, false, null), (plain.Tile, plain.IsSeen, plain.IsUnder, plain.IsIndoors, plain.IsLit, plain.Tree));
        Assert.True(Of(Tile.Stone, row: 500).IsUnder);
        Assert.False(Of(Tile.Stone, row: 499).IsUnder);
        Assert.True(Of(Tile.Air, isIndoors: true).IsIndoors);
        Assert.True(Of(Tile.Lamp, isLit: true).IsLit);

        // Wire shows only to somebody with a cutter, so it is no part of what was seen.
        var wired = Of(Tile.Air, Fitting.Of(Part.Button, hasWire: true, hasWall: true).Switch(true)).Fitting;
        Assert.Equal((Part.Button, false, true, true), (wired.Part, wired.HasWire, wired.HasWall, wired.IsOn));

        // Whatever is on its way through a square is seen in it, unless something else fills it.
        var column = new Column(Here, 0) { Surface = 500 };
        column.Set(501, Tile.Stone);
        Assert.Equal((Tile.Platform, Tile.Stone), (Glimpse.Of(column, 500, false, Tile.Platform).Tile, Glimpse.Of(column, 501, false, Tile.Platform).Tile));
    }

    [Theory]
    [InlineData(0, 3, true)]
    [InlineData(4, 9, true)]
    [InlineData(2, 2, false)]
    public void The_top_of_a_tree_is_seen_as_one(byte kind, int tall, bool hasLeaves)
    {
        var column = new Column(Here, 0) { Surface = 500, TreeKind = kind };
        for (var n = 1; n <= tall; n++) column.Set(500 - n, Tile.Trunk);
        for (var row = 480; row < 505; row++) Assert.Equal(hasLeaves && row == 500 - tall ? kind : null, Glimpse.Of(column, row, false).Tree);
        // Cut through, what is left hanging has no leaves.
        column.Set(499, Tile.Air);
        for (var row = 480; row < 505; row++) Assert.Null(Glimpse.Of(column, row, false).Tree);
    }

    [Fact]
    public void Every_tree_there_is_has_leaves_where_its_trunk_ends()
    {
        var trees = 0;
        foreach (var id in Enumerable.Range(0, 6).Select(n => Here.With(Dial.Trees, 3 * n).With(Dial.Growth, 15 - 3 * n)))
            for (var x = 0; x < 1500; x++)
            {
                var column = Wild.At(id, x);
                var top = column.Surface;
                while (column[top - 1] == Tile.Trunk) top--;
                for (var row = column.Surface - 40; row < column.Surface + 3; row++) Assert.Equal(row == top && top <= column.Surface - 3, column.HasCrownAt(row));
                if (top < column.Surface) trees++;
            }
        Assert.True(trees > 100);
    }

    /// <summary>Against a plain table of every square that was looked at.</summary>
    [Fact]
    public void Seen_things_return_in_any_order() =>
        Gen.Select(Gen.Int[-40, 40], Gen.Int[-3, 40], Gen.Int[0, 2], Gen.Int[0, 5], Gen.Bool).Array[1, 200].Sample(looks =>
        {
            DimensionId[] places = [Here, There, new(0)];
            Glimpse[] things = [Of(Tile.Air), Of(Tile.Stone), Of(Tile.Lamp, isLit: true), Of(Tile.Air, Fitting.Of(Part.Burner)), Of(Tile.Wood, isIndoors: true), default];
            var (seen, table) = (new Recollection(), new Dictionary<(DimensionId, int, int), Glimpse>());
            foreach (var (x, row, place, thing, isLow) in looks)
            {
                var at = isLow ? Column.Height - 1 - row : row;
                var (before, was) = (seen.Changes, seen[places[place], x, at]);
                seen.See(places[place], x, at, things[thing]);
                var isNews = things[thing].IsSeen && at is >= 0 and < Column.Height && things[thing] != was;
                Assert.Equal(before + (isNews ? 1 : 0), seen.Changes);
                if (isNews) table[(places[place], Land.Around(x), at)] = things[thing];
            }
            Check(seen);
            Check(Again(seen));

            void Check(Recollection of)
            {
                foreach (var ((id, x, row), thing) in table) Assert.Equal(thing, of[id, x + Land.Width, row]);
                foreach (var (x, row, place, _, _) in looks)
                    for (var dx = -1; dx <= 1; dx++) Assert.Equal(table.GetValueOrDefault((places[place], Land.Around(x + dx), row)), of[places[place], x + dx, row]);
            }
        }, iter: 300);

    [Fact]
    public void Land_kept_in_a_file_is_remembered_just_the_same()
    {
        var realm = Any.NewRealm();
        var seen = new Recollection();
        foreach (var id in new[] { Town.Dimension, Here })
            for (var x = 0; x < 120; x++)
                for (var row = 300; row < 460; row++) seen.See(id, x, row, Glimpse.Of(realm.Lands.At(id, x), row, x % 2 == 0));
        var again = Again(seen);
        foreach (var id in new[] { Town.Dimension, Here })
            for (var x = -1; x < 121; x++)
                for (var row = 299; row < 461; row++) Assert.Equal(seen[id, x, row], again[id, x, row]);
        Assert.Equal(seen.Pieces, again.Pieces);
    }

    [Fact]
    public void A_file_that_is_damaged_is_never_taken_for_one_that_isnt()
    {
        var seen = new Recollection();
        for (var n = 0; n < 200; n++) seen.See(Here, n, 400, Of(Tile.Stone));
        var good = Unpacked(Bytes(seen));
        Assert.Throws<InvalidDataException>(() => Recollection.Read(new MemoryStream(good)));
        Assert.Throws<InvalidDataException>(() => Recollection.Read(new MemoryStream(Bytes(seen)[..^40])));
        Gen.Select(Gen.Int[0, good.Length - 1], Gen.Byte, Gen.Int[0, 9]).Sample((at, value, cut) =>
        {
            var bad = good.ToArray();
            bad[at] = value;
            if (cut == 0) bad = bad[..at];
            try
            {
                var read = Recollection.Read(new MemoryStream(Packed(bad)));
                // Anything it does make sense of can be kept again.
                Again(read);
            }
            catch (InvalidDataException) { }
        }, iter: 2000);

        // Each of these is something no eye ever saw.
        const int First = 4 + 4 + 4 + 8 + 4 + 2;
        var square = Enumerable.Range(0, 768 / 3).First(n => good[First + n * 3 + 2] != 0);
        foreach (var (byteOf, value) in new[] { (0, (byte)250), (1, (byte)0x80), (1, (byte)31), (2, (byte)0x05), (2, (byte)0x8F), (2, (byte)0x88) })
        {
            var bad = good.ToArray();
            bad[First + square * 3 + byteOf] = value;
            Assert.Throws<InvalidDataException>(() => Recollection.Read(new MemoryStream(Packed(bad))));
        }
        // Nor is something else a memory, or one of land that has been made anew since.
        foreach (var at in new[] { 0, 4 })
        {
            var other = good.ToArray();
            other[at] ^= 2;
            Assert.Throws<InvalidDataException>(() => Recollection.Read(new MemoryStream(Packed(other))));
        }
    }

    [Fact]
    public void A_memory_with_impossible_counts_is_refused()
    {
        var seen = new Recollection();
        seen.See(Here, 0, 400, Of(Tile.Stone));
        var good = Unpacked(Bytes(seen));
        var most = Land.Width / Recollection.Side * (Column.Height / Recollection.Side);
        foreach (var (at, count) in new[] { (8, -1), (20, -1), (20, most + 1) })
        {
            var bad = good.ToArray();
            BinaryPrimitives.WriteInt32LittleEndian(bad.AsSpan(at), count);
            Assert.Throws<InvalidDataException>(() => Recollection.Read(new MemoryStream(Packed(bad))));
        }
    }

    [Fact]
    public void What_was_only_passed_through_goes_before_what_somebody_knows_well()
    {
        const int Most = 400;
        var (seen, home) = (new Recollection(Most), Here.With(Dial.Ore, 1));
        for (var x = 0; x < 160; x += 16) for (var row = 0; row < 320; row += 16) seen.See(home, x, row, Of(Tile.Wood));
        Assert.Equal(200, seen.Pieces);
        // A long walk through shadow, that leaves two pieces of each dimension behind.
        DimensionId Step(int n) => new((ulong)n + 1);
        for (var n = 0; n < 1000; n++)
        {
            seen.See(Step(n), 0, 0, Of(Tile.Stone));
            seen.See(Step(n), 0, 16, Of(Tile.Stone));
            Assert.InRange(seen.Pieces, 1, Most);
        }
        Assert.Equal((Tile.Wood, Tile.Wood), (seen[home, 0, 0].Tile, seen[home, 159 / 16 * 16, 304].Tile));
        for (var n = 1000 - Recollection.Fresh; n < 1000; n++) Assert.Equal(Tile.Stone, seen[Step(n), 0, 16].Tile);
        Assert.False(seen.Knows(Step(0)));
        Assert.Equal(Most, seen.Pieces);

        // However little was seen of somewhere, it isn't forgotten as soon as it is left.
        seen.See(new(5000), 0, 0, Of(Tile.Stone));
        for (var n = 1000; n < 1000 + Recollection.Fresh - 1; n++) foreach (var row in new[] { 0, 16 }) seen.See(Step(n), 0, row, Of(Tile.Stone));
        Assert.True(seen.Knows(new(5000)) && seen.Knows(home));

        // Somewhere so big that nothing else fits beside it, nor even all of itself.
        for (var x = 0; x < 656; x += 16) for (var row = 0; row < 160; row += 16) seen.See(There, x, row, Of(Tile.Sand));
        Assert.Equal((410, false), (seen.Pieces, seen.Knows(home)));
        Assert.Equal((Tile.Sand, Tile.Sand), (seen[There, 0, 0].Tile, seen[There, 640, 144].Tile));
    }

    [Fact]
    public void Something_that_moves_is_never_remembered_in_two_places()
    {
        var seen = new Recollection();
        // An elevator goes up from row 600, and is itself in the way of seeing the floor it leaves.
        for (var row = 590; row <= 601; row++) seen.See(Here, 5, row, Of(Tile.Air, isIndoors: true));
        for (var row = 600; row >= 595; row--)
        {
            seen.Follow(1, Here, [(new(5, row), Tile.Platform)], _ => true);
            seen.See(Here, 5, row, Of(Tile.Platform, isIndoors: true));
            for (var other = 590; other <= 601; other++) Assert.Equal((other == row ? Tile.Platform : Tile.Air, true), (seen[Here, 5, other].Tile, seen[Here, 5, other].IsIndoors));
        }

        // Another of the same is another matter, and so is what somebody built where it was before it was seen again.
        seen.Follow(2, Here, [(new(9, 600), Tile.Platform)], _ => true);
        seen.See(Here, 9, 600, Of(Tile.Platform));
        seen.See(Here, 5, 595, Of(Tile.Stone));
        seen.Follow(1, Here, [(new(5 + Land.Width, 592), Tile.Platform)], _ => true);
        Assert.Equal((Tile.Platform, Tile.Stone), (seen[Here, 9, 600].Tile, seen[Here, 5, 595].Tile));
        // Once round the world is the same place.
        seen.Follow(2, Here, [(new(9 + Land.Width, 600), Tile.Platform)], _ => true);
        Assert.Equal(Tile.Platform, seen[Here, 9, 600].Tile);
        // Nothing is made out of a place never seen.
        seen.Follow(3, Here, [(new(20, 600), Tile.Platform)], _ => true);
        seen.Follow(3, Here, [(new(20, 599), Tile.Platform)], _ => true);
        Assert.False(seen[Here, 20, 600].IsSeen);
    }

    [Fact]
    public void Offscreen_parts_keep_their_place()
    {
        var seen = new Recollection();
        (Spot, Tile)[] whole = [(new(-1, 600), Tile.Wood), (new(0, 600), Tile.Wood), (new(1, 600), Tile.Wood)];
        foreach (var (square, _) in whole) seen.See(Here, square.X, square.Row, Of(Tile.Wood));
        seen.Follow(1, Here, whole, _ => true);
        // The picture has gone on to begin at column 1.
        seen.Follow(1, Here, whole[2..], x => x >= 1);
        Assert.All(whole, w => Assert.Equal(Tile.Wood, seen[Here, w.Item1.X, 600].Tile));
        // And back, by when it has gone up.
        seen.Follow(1, Here, [.. whole.Select(w => (new Spot(w.Item1.X, 599), w.Item2))], _ => true);
        Assert.All(whole, w => Assert.Equal((true, Tile.Air), (seen[Here, w.Item1.X, 600].IsSeen, seen[Here, w.Item1.X, 600].Tile)));
    }

    /// <summary>Which dimension was seen longest ago is kept too, or whoever came back would forget the wrong ones.</summary>
    [Fact]
    public void What_was_seen_longest_ago_goes_first_even_after_a_night()
    {
        var seen = new Recollection(3);
        DimensionId[] ids = [new(5), new(9), new(2)];
        foreach (var id in ids) seen.See(id, 0, 0, Of(Tile.Stone));
        _ = seen[ids[0], 0, 0];
        seen.See(new(7), 0, 0, Of(Tile.Stone));
        Assert.Equal([true, false, true], ids.Select(seen.Knows));

        var order = Unpacked(Bytes(seen));
        Assert.Equal([2UL, 5UL, 7UL], Enumerable.Range(0, 3).Select(n => BitConverter.ToUInt64(order, 12 + n * (8 + 4 + 2 + 768))));
    }

    private static Recollection Again(Recollection seen) => Recollection.Read(new MemoryStream(Bytes(seen)));

    private static byte[] Bytes(Recollection seen)
    {
        var to = new MemoryStream();
        seen.Write(to);
        return to.ToArray();
    }

    private static byte[] Unpacked(byte[] file)
    {
        var to = new MemoryStream();
        using (var from = new System.IO.Compression.GZipStream(new MemoryStream(file), System.IO.Compression.CompressionMode.Decompress)) from.CopyTo(to);
        return to.ToArray();
    }

    private static byte[] Packed(byte[] file)
    {
        var to = new MemoryStream();
        using (var into = new System.IO.Compression.GZipStream(to, System.IO.Compression.CompressionLevel.Fastest)) into.Write(file);
        return to.ToArray();
    }
}
