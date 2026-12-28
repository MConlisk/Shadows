using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

public class WorldTests
{
    [Fact]
    public void What_you_build_is_still_there_after_the_land_has_been_forgotten_and_remade()
    {
        var edits = new EditBook();
        var lands = new Lands(Any.Land, edits, new ClaimBook());
        var row = lands.At(Any.Middle, 10).Surface - 5;
        lands.Change(Any.Middle, 10, row, Tile.Wood);
        for (var x = 100; x < 100 + 6500; x++) lands.At(x % 2 == 0 ? Any.Middle : Any.Middle.Turn(Dial.Hills, 1), x); // Enough to push it out.
        Assert.Equal(Tile.Wood, lands.At(Any.Middle, 10)[row]);
        Assert.Equal(Tile.Wood, new Lands(Any.Land, edits, new ClaimBook()).At(Any.Middle, 10 + Land.Width)[row]);
    }

    [Fact]
    public void Building_in_one_dimension_leaves_its_neighbours_untouched()
    {
        var edits = new EditBook();
        var lands = new Lands(Any.Land, edits, new ClaimBook());
        lands.Change(Any.Middle, 10, 200, Tile.Wood);
        foreach (var dial in Enum.GetValues<Dial>()) Assert.NotEqual(Tile.Wood, lands.At(Any.Middle.Turn(dial, 1), 10)[200]);
        Assert.Equal([Any.Middle], edits.Touched);
    }

    [Fact]
    public void Changes_survive_being_packed() =>
        Gen.Select(Any.Id, Gen.Select(Gen.Int[-9000, 9000], Gen.Int[0, Column.Height - 1], Gen.Int[0, 15]).Array[0, 60]).Sample((id, changes) =>
        {
            var book = new EditBook();
            foreach (var (x, row, tile) in changes) book.Record(id, x, row, (Tile)tile);
            var copy = new EditBook();
            return copy.TryUnpack(id, book.Pack(id)) && copy.Pack(id).AsSpan().SequenceEqual(book.Pack(id));
        });

    [Fact]
    public void Damaged_changes_are_refused_and_change_nothing()
    {
        var book = new EditBook();
        book.Record(Any.Middle, 5, 300, Tile.Stone);
        var good = book.Pack(Any.Middle);
        byte[][] bad = [[], good[..^1], [.. good, 0], With(0, 9), With(4, 99), With(8, 200), With(13, 0xFF), With(15, 0xFF), With(16, 200)];
        var copy = new EditBook();
        Assert.All(bad, b => Assert.False(copy.TryUnpack(Any.Middle, b)));
        Assert.Empty(copy.Touched);

        byte[] With(int at, byte value)
        {
            var b = good.ToArray();
            b[at] = value;
            return b;
        }
    }

    [Fact]
    public void A_save_brings_everything_back()
    {
        var (journey, edits, claims, _) = Any.NewJourney();
        claims.Place("ash", Any.Middle, 9, 300);
        claims.Grow("ash", 12);
        claims.Place("birch", Any.Middle.Turn(Dial.Ore, 2), 700, 310);
        journey.Pack.Add(Tile.Wood, 12);
        edits.Record(Any.Middle, 3, 250, Tile.Wood);
        edits.Record(Any.Middle.Turn(Dial.Air, 1), 4, 260, Tile.Air);

        var bytes = Write();
        var back = SavedGame.Read(new MemoryStream(bytes));
        Assert.Equal(1UL, back.Seed);
        Assert.Equal((journey.Here, journey.Body.X, journey.Body.Feet), (back.Journey.Here, back.Journey.Body.X, back.Journey.Body.Feet));
        Assert.Equal(12, back.Journey.Pack[Tile.Wood]);
        Assert.Equal(Tile.Wood, back.Journey.TileAt(3, 250));
        Assert.Equal(claims.All.OrderBy(c => c.Holder), back.Claims.All.OrderBy(c => c.Holder));
        Assert.Equal(ClaimBook.FirstReach + 12, back.Claims.ReachOf("ash"));

        byte[] Write()
        {
            var to = new MemoryStream();
            SavedGame.Write(to, 1, edits, claims, journey);
            return to.ToArray();
        }
    }

    [Fact]
    public void A_damaged_save_is_refused_and_never_crashes()
    {
        var (journey, edits, claims, _) = Any.NewJourney();
        claims.Place("ash", Any.Middle, 9, 300);
        claims.Grow("ash", 12);
        journey.Pack.Add(Tile.Stone, 3);
        edits.Record(Any.Middle, 3, 250, Tile.Wood);
        var to = new MemoryStream();
        SavedGame.Write(to, 1, edits, claims, journey);
        var good = to.ToArray();

        for (var length = 0; length < good.Length; length++) Assert.Throws<InvalidDataException>(() => SavedGame.Read(new MemoryStream(good[..length])));
        Gen.Select(Gen.Int[0, good.Length - 1], Gen.Byte).Sample((at, value) =>
        {
            var bad = good.ToArray();
            bad[at] = value;
            try { SavedGame.Read(new MemoryStream(bad)); }
            catch (InvalidDataException) { }
        }, iter: 400);
    }

    [Fact]
    public void A_save_from_before_claim_stones_still_opens_with_the_stone_back_in_hand()
    {
        var to = new MemoryStream();
        using (var w = new BinaryWriter(to, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(0x31574853u);
            w.Write(Land.Version);
            w.Write(1UL);
            w.Write(1);
            w.Write(Any.Middle.Code);
            w.Write("ash");
            w.Write(0);
            w.Write("ash");
            w.Write(Any.Middle.Code);
            w.Write(4.5);
            w.Write(300.0);
            w.Write(1);
            w.Write((byte)Tile.Wood);
            w.Write(7);
        }
        to.Position = 0;
        var back = SavedGame.Read(to);
        Assert.Empty(back.Claims.All);
        Assert.Equal(1, back.Journey.Has(Tile.ClaimStone));
        Assert.Equal(7, back.Journey.Pack[Tile.Wood]);
    }
}
