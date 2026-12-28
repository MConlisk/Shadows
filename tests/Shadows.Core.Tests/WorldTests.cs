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
        Assert.True(ash.Quests.TryTake(ash.Quests.Offers("ash", Trade.Hunting)[1]));
        realm.Edits.Record(Any.Middle, 3, 250, Tile.Wood);
        realm.Edits.Record(Any.Middle.Turn(Dial.Air, 1), 4, 260, Tile.Air);
        realm.Leave(birch);

        var back = SavedRealm.Read(new MemoryStream(Bytes(realm)));
        Assert.Empty(back.Here);
        Assert.Equal(Entry.Welcome, back.Join("key of ash", "ash", false, out var again));
        Assert.Equal((ash.Journey.Here, ash.Journey.Body.X, ash.Journey.Body.Feet), (again!.Journey.Here, again.Journey.Body.X, again.Journey.Body.Feet));
        Assert.Equal(12, again.Journey.Pack[Tile.Wood]);
        Assert.Equal(ash.Quests.Taken, again.Quests.Taken);
        Assert.Equal(ash.Journey.Character.State, again.Journey.Character.State);
        Assert.Equal((130, 800, 20), (again.Journey.Character.FullHealth, again.Journey.Character.Carries, again.Journey.Character.Unspent));
        Assert.Equal(Tile.Wood, back.Lands.At(Any.Middle, 3)[250]);
        Assert.Equal(realm.Claims.All.OrderBy(c => c.Holder), back.Claims.All.OrderBy(c => c.Holder));
        Assert.Equal(ClaimBook.FirstReach + 12, back.Claims.ReachOf("ash"));
        Assert.Equal(Entry.NameTaken, back.Join("another key", "Birch", false, out _));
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
        ash.Quests.TryTake(ash.Quests.Offers("ash", Trade.Gathering)[0]);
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

    /// <summary>How it was written before a world was told from others: without the last eight bytes.</summary>
    private static byte[] BytesBeforeWorlds(Realm realm) => Bytes(realm)[..^8];

    /// <summary>And before anybody could arrange their belt: without the last eighty bytes about its one player, which only three counts come after.</summary>
    private static byte[] BytesBeforeBelts(Realm realm)
    {
        var now = BytesBeforeWorlds(realm);
        if (!realm.Everybody().Any()) return now;
        Assert.Equal((1, 0), (realm.Everybody().Count(), realm.Bundles.Count));
        return [.. now[..^92], .. now[^12..]];
    }

    /// <summary>And before anything could move: without the count of what does, after a head of 17 bytes and three empty lists.</summary>
    private static byte[] BytesBeforeMachines(Realm realm)
    {
        var now = BytesBeforeBelts(realm);
        Assert.Equal((0, 0, 0), (realm.Claims.All.Count(), realm.Claims.Grown.Count, realm.Edits.Touched.Count));
        return [.. now[..29], .. now[33..]];
    }

    [Fact]
    public void A_world_is_always_the_same_one_and_never_another()
    {
        var realm = Any.NewRealm();
        Assert.NotEqual(realm.World, Any.NewRealm().World);
        Assert.Equal(realm.World, SavedRealm.Read(new MemoryStream(Bytes(realm))).World);
        // One from before that is given a name of its own, and keeps it from then on.
        var before = BytesBeforeWorlds(realm);
        before[3] = (byte)('9' + 2);
        var old = SavedRealm.Read(new MemoryStream(before));
        Assert.NotEqual(realm.World, old.World);
        Assert.Equal(old.World, SavedRealm.Read(new MemoryStream(Bytes(old))).World);
    }

    [Fact]
    public void A_belt_is_kept_as_it_was_arranged_and_a_save_from_before_there_was_one_still_opens()
    {
        var realm = Any.NewRealm();
        var ash = Any.Enter(realm, "ash");
        realm.Arrange(ash, Belt.Empty.With(3, Tile.Wood).With(39, Item.Cutter).With(12, Part.WallSpinner));
        ash.Journey.Pack.Add(Tile.Gold, 2);
        Assert.Equal(ash.Belt, Back(Bytes(realm)).Belt);
        var before = BytesBeforeBelts(realm);
        before[3] = (byte)'9';
        var back = Back(before);
        Assert.Equal((Belt.Empty, 2), (back.Belt, back.Journey.Pack[Tile.Gold]));
        // One thing in two places, and something there isn't.
        var bad = Bytes(realm);
        Assert.Equal((byte)Tile.Wood, bad[^94]);
        bad[^92] = (byte)Tile.Wood;
        Assert.Throws<InvalidDataException>(() => Back(bad));
        bad[^92] = 250;
        Assert.Throws<InvalidDataException>(() => Back(bad));

        static Traveller Back(byte[] save)
        {
            SavedRealm.Read(new MemoryStream(save)).Join("key of ash", "ash", false, out var again);
            return again!;
        }
    }

    [Fact]
    public void A_save_from_before_there_were_chests_still_opens_and_one_from_a_later_game_says_so()
    {
        var realm = Any.NewRealm(mode: Mode.Hardcore);
        realm.Leave("birch", Any.Middle, 7.5, 300, [(Tile.Gold, 2)]);
        // The same as now, but for its number and the counts of chests and of teams at its end.
        var before = BytesBeforeMachines(realm)[..^8];
        before[3] = (byte)'4';
        var back = SavedRealm.Read(new MemoryStream(before));
        Assert.Equal((Mode.Hardcore, 1), (back.Mode, back.Bundles.Count));
        Assert.Empty(back.Chests.Filled);
        before[3] = (byte)('9' + 4);
        Assert.Contains("newer", Assert.Throws<InvalidDataException>(() => SavedRealm.Read(new MemoryStream(before))).Message);
    }

    [Fact]
    public void Whoever_played_before_there_were_classes_has_learnt_from_what_they_did()
    {
        var realm = Any.NewRealm();
        var ash = Any.Enter(realm, "ash");
        ash.Quests.Restore(3, []);
        ash.Journey.Pack.Add(Tile.Stone, 5000);
        // The same as now, but for its number, the last seventeen bytes about its one player, and the count of teams at its end.
        var now = BytesBeforeMachines(realm);
        byte[] before = [.. now[..^29], .. now[^12..^4]];
        before[3] = (byte)'5';
        var back = SavedRealm.Read(new MemoryStream(before));
        Assert.Equal(Entry.Welcome, back.Join("key of ash", "ash", false, out var again));
        Assert.Equal((CharacterClass.None, 150, 3), (again!.Journey.Character.Class, again.Journey.Character.Experience, again.Journey.Character.Level));
        // Nothing is taken from anyone who had more than they could carry now, but they can take up nothing else.
        Assert.Equal((5000, 0), (again.Journey.Pack[Tile.Stone], again.Journey.RoomFor(Tile.Lamp)));
    }

    [Fact]
    public void How_someone_looks_is_kept_and_whoever_never_chose_looks_the_way_their_name_does()
    {
        var realm = Any.NewRealm();
        var ash = Any.Enter(realm, "ash");
        Assert.Equal(Looks.Of("ash"), ash.Journey.Character.Looks);
        Any.School(ash.Journey.Character, CharacterClass.Smith, (AttributeKind.Skill, 9));
        var chosen = Looks.Any(new Random(3));
        realm.Dress(ash, chosen);
        Assert.Equal(ash.Journey.Character.State, Back(Bytes(realm)));
        var now = BytesBeforeMachines(realm);
        // From before anyone could choose: the same, but for its number, the last eight bytes about its one player, and the count of teams at its end.
        byte[] before = [.. now[..^20], .. now[^12..^4]];
        before[3] = (byte)'6';
        Assert.Equal(ash.Journey.Character.State with { Looks = Looks.Of("ash") }, Back(before));

        static CharacterState Back(byte[] save)
        {
            SavedRealm.Read(new MemoryStream(save)).Join("key of ash", "ash", false, out var again);
            return again!.Journey.Character.State;
        }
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

    [Fact]
    public void A_save_from_before_there_was_anything_to_make_opens_as_a_normal_world()
    {
        var to = new MemoryStream();
        using (var w = new BinaryWriter(to, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(0x33574853u);
            w.Write(Land.Version);
            w.Write(1UL);
            w.Write(1);
            w.Write("ash");
            w.Write(Any.Middle.Code);
            foreach (var n in new[] { 9, 300, 24, 24 }) w.Write(n);
            w.Write(0); // Nobody's reach has grown,
            w.Write(0); // and nothing is built.
            w.Write(1);
            w.Write("key of ash");
            w.Write("ash");
            w.Write(Any.Middle.Code);
            w.Write(4.5);
            w.Write(300.0);
            w.Write(62.5);
            w.Write(2);
            w.Write((byte)Tile.Wood);
            w.Write(7);
            w.Write((byte)Tile.Lamp);
            w.Write(300);
            w.Write(3);
            w.Write(0);
        }
        to.Position = 0;
        var back = SavedRealm.Read(to);
        Assert.Equal((Mode.Normal, 0), (back.Mode, back.Bundles.Count));
        Assert.Equal(Entry.Welcome, back.Join("key of ash", "ash", false, out var ash));
        Assert.Equal((7, 300, 0), (ash!.Journey.Pack[Tile.Wood], ash.Journey.Pack[Tile.Lamp], ash.Journey.Has(Tile.ClaimStone)));
        Assert.Equal((62.5, 3), (ash.Journey.Health, ash.Quests.Finished));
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
        var back = SavedRealm.Read(to);
        Assert.Empty(back.Claims.All);
        // It had one player in it, and they are whoever's computer it is on. Nobody who comes calling can be them.
        back.Join("a guest", "cedar", false, out var guest);
        Assert.Empty(guest!.Journey.Pack.Counts);
        Assert.Equal(Entry.Welcome, back.Join("the owner", "Rowan", true, out var owner));
        Assert.Equal(1, owner!.Journey.Has(Tile.ClaimStone));
        Assert.Equal(7, owner.Journey.Pack[Tile.Wood]);
    }
}
