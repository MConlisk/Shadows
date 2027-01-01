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
    public void How_worn_a_column_is_only_noted_where_there_are_squares()
    {
        var column = new Column(Any.Middle, 0);
        column.SetWorn(-1);
        column.SetWorn(Column.Height);
        Assert.DoesNotContain(Enumerable.Range(0, Column.Height), column.IsWorn);
        column.SetWorn(100);
        Assert.True(column.IsWorn(100));
        Assert.False(column.IsWorn(-1));
        Assert.False(column.IsWorn(Column.Height));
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
        byte[][] bad = [[], good[..^1], [.. good, 0], With(0, 9), With(4, 99), With(8, 200), With(13, 0xFF), With(15, 0x7F), With(16, 200), With(17, 1), With(21, 1)];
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
    public void A_save_brings_everything_and_everyone_back()
    {
        var realm = Any.NewRealm();
        var ash = Any.Enter(realm, "ash");
        var birch = Any.Enter(realm, "birch");
        realm.Claims.Place("ash", Any.Middle, 9, 300);
        realm.Claims.Grow("ash", 12);
        realm.Claims.Place("birch", Any.Middle.Turn(Dial.Ore, 2), 700, 310);
        ash.Journey.Pack.Add(Tile.Wood, 12);
        Any.School(ash.Journey.Character, CharacterClass.Builder, (AttributeKind.Toughness, 9), (AttributeKind.Strength, 5));
        Assert.True(ash.Quests.TryTake(ash.Quests.Offers(realm.Seed, "ash", Trade.Hunting)[1]));
        realm.Edits.Record(Any.Middle, 3, 250, Tile.Wood);
        realm.Edits.Record(Any.Middle.Turn(Dial.Air, 1), 4, 260, Tile.Air);
        realm.Leave(birch);

        var back = SavedRealm.Read(new MemoryStream(Bytes(realm)));
        Assert.Empty(back.Here);
        Assert.Equal(Entry.Welcome, back.Join("key of ash", "ash", out var again));
        Assert.Equal((ash.Journey.Here, ash.Journey.Body.X, ash.Journey.Body.Feet), (again!.Journey.Here, again.Journey.Body.X, again.Journey.Body.Feet));
        Assert.Equal(12, again.Journey.Pack[Tile.Wood]);
        Assert.Equal(ash.Quests.Taken, again.Quests.Taken);
        Assert.Equal(ash.Journey.Character.State, again.Journey.Character.State);
        Assert.Equal((130, 800, 20), (again.Journey.Character.FullHealth, again.Journey.Character.Carries, again.Journey.Character.Unspent));
        Assert.Equal(Tile.Wood, back.Lands.At(Any.Middle, 3)[250]);
        Assert.Equal(realm.Claims.All.OrderBy(c => c.Holder), back.Claims.All.OrderBy(c => c.Holder));
        Assert.Equal(ClaimBook.FirstReach + 12, back.Claims.ReachOf("ash"));
        Assert.Equal(Entry.NameTaken, back.Join("another key", "Birch", out _));
    }

    [Fact]
    public void A_damaged_save_is_refused_and_never_crashes()
    {
        var realm = Any.NewRealm(mode: Mode.Hardcore);
        realm.Leave("birch", Any.Middle, 7.5, 300, [(Tile.Gold, 2), (new Item(Gear.Spear, Grade.EnhancedIron), 1)]);
        var ash = Any.Enter(realm, "ash");
        realm.Claims.Place("ash", Any.Middle, 9, 300);
        realm.Claims.Grow("ash", 12);
        ash.Journey.Pack.Add(Tile.Stone, 3);
        Any.School(ash.Journey.Character, CharacterClass.Warden, (AttributeKind.Skill, 8));
        ash.Quests.TryTake(ash.Quests.Offers(realm.Seed, "ash", Trade.Gathering)[0]);
        realm.Edits.Record(Any.Middle, 3, 250, Tile.Wood);
        realm.Edits.Record(Any.Middle, 4, 250, Tile.ChestWest);
        realm.Edits.Record(Any.Middle, 5, 250, Tile.ChestEast);
        realm.Chests.At(Any.Middle, 5, 250, Tile.ChestEast).Add(Tile.Iron, 640);
        var good = Bytes(realm);

        for (var length = 0; length < good.Length; length++) Assert.Throws<InvalidDataException>(() => SavedRealm.Read(new MemoryStream(good[..length])));
        Gen.Select(Gen.Int[0, good.Length - 1], Gen.Byte).Sample((at, value) =>
        {
            var bad = good.ToArray();
            bad[at] = value;
            try { SavedRealm.Read(new MemoryStream(bad)); }
            catch (InvalidDataException) { }
        }, iter: 400);
    }

    private static byte[] Bytes(Realm realm)
    {
        var to = new MemoryStream();
        SavedRealm.Write(to, realm);
        return to.ToArray();
    }

    [Fact]
    public void A_world_is_always_the_same_one_and_never_another()
    {
        var realm = Any.NewRealm();
        Assert.NotEqual(realm.World, Any.NewRealm().World);
        Assert.Equal(realm.World, SavedRealm.Read(new MemoryStream(Bytes(realm))).World);
    }

    [Fact]
    public void A_belt_is_kept_as_it_was_arranged()
    {
        var realm = Any.NewRealm();
        var ash = Any.Enter(realm, "ash");
        realm.Arrange(ash, Belt.Empty.With(3, Tile.Wood).With(39, Item.Cutter).With(12, Part.WallSpinner));
        Assert.Equal(ash.Belt, Back(Bytes(realm)).Belt);
        // One thing in two places, and something there isn't.
        var bad = Bytes(realm);
        // From the end: the belt, the cards after it, and the darkness, the vendors and what became of the ruins after everything.
        var (wood, other) = (bad.Length - 99 - 66, bad.Length - 97 - 66);
        Assert.Equal((byte)Tile.Wood, bad[wood]);
        bad[other] = (byte)Tile.Wood;
        Assert.Throws<InvalidDataException>(() => Back(bad));
        bad[other] = 250;
        Assert.Throws<InvalidDataException>(() => Back(bad));

        static Traveller Back(byte[] save)
        {
            SavedRealm.Read(new MemoryStream(save)).Join("key of ash", "ash", out var again);
            return again!;
        }
    }

    [Fact]
    public void A_save_from_any_other_version_is_refused_and_says_so()
    {
        var save = Bytes(Any.NewRealm());
        var now = save[3];
        for (var other = 0; other < 256; other++)
        {
            save[3] = (byte)other;
            if (other == now) SavedRealm.Read(new MemoryStream(save));
            else Assert.Contains("different version", Assert.Throws<InvalidDataException>(() => SavedRealm.Read(new MemoryStream(save))).Message);
        }
    }

    [Fact]
    public void How_someone_looks_is_kept_and_whoever_has_not_chosen_looks_the_way_their_name_does()
    {
        var realm = Any.NewRealm();
        var ash = Any.Enter(realm, "ash");
        Assert.Equal(Looks.Of("ash"), ash.Journey.Character.Looks);
        Any.School(ash.Journey.Character, CharacterClass.Smith, (AttributeKind.Skill, 9));
        var chosen = Looks.Any(new Random(3));
        realm.Dress(ash, chosen);
        SavedRealm.Read(new MemoryStream(Bytes(realm))).Join("key of ash", "ash", out var again);
        Assert.Equal(ash.Journey.Character.State, again!.Journey.Character.State);
    }

    [Fact]
    public void Whoever_has_said_what_they_are_is_remembered_even_if_they_did_nothing_else()
    {
        var realm = Any.NewRealm();
        foreach (var who in new[] { CharacterClass.None, CharacterClass.Builder })
        {
            var ash = Any.Enter(realm, "ash");
            realm.Choose(ash, who);
            realm.Leave(ash);
            Assert.Equal(who == CharacterClass.None ? 0 : 1, realm.Everybody().Count());
        }
        Assert.Equal(CharacterClass.Builder, Any.Enter(realm, "ash").Journey.Character.Class);
    }
}
