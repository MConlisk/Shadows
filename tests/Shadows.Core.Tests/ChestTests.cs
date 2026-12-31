using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

public class ChestTests
{
    private const int Floor = 260;

    [Fact]
    public void Two_side_by_side_become_one_and_a_third_stands_alone()
    {
        var (realm, ash) = Room();
        foreach (var x in new[] { 3, 2, 4 }) SetDown(realm, ash, x);
        Assert.Equal([Tile.Air, Tile.ChestWest, Tile.ChestEast, Tile.Chest], Row(realm, 1, 4));
        SetDown(realm, ash, 5);
        Assert.Equal([Tile.ChestWest, Tile.ChestEast, Tile.ChestWest, Tile.ChestEast], Row(realm, 2, 4));

        // Whichever half is opened it is the same chest, with twice the room.
        realm.Open(ash, At(2));
        var chest = ash.Journey.Opened;
        Assert.Equal(2 * Chest.PlacesEach, chest!.Places);
        realm.Open(ash, At(3));
        Assert.Same(chest, ash.Journey.Opened);

        // Dig up a half and the other half is a chest again, ready to pair with the next.
        Dig(realm, ash, 3);
        Assert.Equal([Tile.Chest, Tile.Air, Tile.ChestWest], Row(realm, 2, 3));
        Assert.Equal((Chest.PlacesEach, 8 - 4 + 1), (chest.Places, ash.Journey.Pack[Tile.Chest]));
        SetDown(realm, ash, 1);
        Assert.Equal([Tile.ChestWest, Tile.ChestEast, Tile.Air], Row(realm, 1, 3));
        realm.Open(ash, At(1));
        Assert.Same(chest, ash.Journey.Opened);
    }

    [Fact]
    public void A_chest_wants_a_floor_gets_in_nobodys_way_and_leaves_no_echo()
    {
        var (realm, ash) = Room();
        Assert.False(ash.Journey.CanPlace(new Spot(2, Floor - 3), Tile.Chest));
        for (var x = 2; x < 6; x++) SetDown(realm, ash, x);
        Walk(realm, ash, 7);
        Assert.True(ash.Journey.Body.X > 6.5);
        var next = Any.Click(Any.Middle, Dimensions.Dial.Grass);
        Assert.DoesNotContain(Enumerable.Range(2, 4), x => realm.Lands.At(next, x).Raw.ToArray().Any(t => t.IsChest()));
    }

    [Fact]
    public void Two_chests_meet_across_the_seam_of_the_world()
    {
        var (realm, ash) = Room(at: 0);
        ash.Journey.Pack.Add(Tile.Stone, 5);
        SetDown(realm, ash, 0);
        realm.Open(ash, At(0));
        realm.PutIn(ash, Tile.Stone, 5);
        SetDown(realm, ash, -1);
        Assert.Equal((Tile.ChestWest, Tile.ChestEast), (realm.Lands.At(Any.Middle, Land.Width - 1)[Floor - 1], realm.Lands.At(Any.Middle, 0)[Floor - 1]));
        Assert.Equal((Land.Width - 1, 5), (ash.Journey.Opened!.X, ash.Journey.Opened.Holds[Tile.Stone]));
        var back = Again(realm);
        Assert.Equal(5, Assert.Single(back.Chests.Filled).Holds[Tile.Stone]);
        Dig(realm, ash, -1);
        realm.Open(ash, At(0));
        Assert.Equal((0, 5), (ash.Journey.Opened!.X, ash.Journey.Opened.Holds[Tile.Stone]));
    }

    [Fact]
    public void A_chest_takes_what_it_has_room_for_and_what_a_lost_half_held_comes_away_with_it()
    {
        var (realm, ash) = Room();
        ash.Journey.Pack.Add(Tile.Stone, 10_000);
        ash.Journey.Pack.Add(Tile.Gold, 7);
        SetDown(realm, ash, 2);
        SetDown(realm, ash, 3);
        realm.Open(ash, At(2));
        realm.PutIn(ash, Tile.Gold, 50);
        realm.PutIn(ash, Tile.Stone, int.MaxValue);
        var chest = ash.Journey.Opened!;
        Assert.Equal((7, 3900, 40), (chest.Holds[Tile.Gold], chest.Holds[Tile.Stone], chest.PlacesUsed));
        Assert.Equal((93, 0, 0), (chest.RoomFor(Tile.Gold), chest.RoomFor(Tile.Stone), chest.RoomFor(Tile.Iron)));
        Assert.Equal(40, chest.Piles.Count());
        // They have far too much already, and can take nothing until they put some of it down.
        realm.TakeOut(ash, Tile.Stone, 30);
        Assert.Equal((0, 6100), (chest.RoomFor(Tile.Stone), ash.Journey.Pack[Tile.Stone]));
        realm.Drop(ash, Tile.Stone, 6000);
        realm.TakeOut(ash, Tile.Stone, 30);
        Assert.Equal(30, chest.RoomFor(Tile.Stone));
        foreach (var nonsense in new[] { 0, -5, int.MinValue })
        {
            realm.PutIn(ash, Tile.Stone, nonsense);
            realm.TakeOut(ash, Tile.Stone, nonsense);
        }
        // The claim stone is never carried like other things, so it can't be put away and lost.
        realm.PutIn(ash, Tile.ClaimStone, 1);
        Assert.Equal((3870, 130, 2), (chest.Holds[Tile.Stone], ash.Journey.Pack[Tile.Stone], chest.Holds.Count));

        // What comes away is more than they can carry, so the rest lies at their feet.
        Dig(realm, ash, 2);
        Assert.Equal((20, 10_000, 7), (chest.PlacesUsed, chest.Holds[Tile.Stone] + Had(Tile.Stone), chest.Holds.GetValueOrDefault(Tile.Gold) + Had(Tile.Gold)));
        Dig(realm, ash, 3);
        Assert.Equal((10_000, 7, 8), (Had(Tile.Stone), Had(Tile.Gold), Had(Tile.Chest)));
        Assert.InRange(ash.Journey.Pack.Weight, ash.Journey.Character.Carries - 5, ash.Journey.Character.Carries);
        Assert.Empty(realm.Chests.Filled);
        Assert.Null(ash.Journey.Opened);

        long Had(Item item) => ash.Journey.Pack[item] + Any.Lying(realm, item);
    }

    [Theory]
    [InlineData(Mode.Normal)]
    [InlineData(Mode.Hardcore)]
    public void On_claimed_land_a_chest_opens_to_its_holder_and_only_a_hardcore_raider_can_break_it(Mode mode)
    {
        var (realm, ash) = Room(mode);
        var birch = Enter(realm, "birch");
        var told = new List<(string Who, Notice Notice)>();
        realm.Told += (t, notice) => told.Add((t.Name, notice));
        ash.Journey.Pack.Add(Tile.Gold, 9);
        SetDown(realm, ash, 2);
        realm.Open(ash, At(2));
        realm.PutIn(ash, Tile.Gold, 9);

        // On wild land it is anyone's.
        realm.Open(birch, At(2));
        Assert.Same(ash.Journey.Opened, birch.Journey.Opened);
        realm.Claims.Place("ash", Any.Middle, 10, Floor - 1);
        realm.TakeOut(birch, Tile.Gold, 9);
        realm.Act(birch, new Intent());
        Assert.Null(birch.Journey.Opened);
        realm.Open(birch, At(2));
        Assert.Null(birch.Journey.Opened);
        Assert.Null(birch.Journey.UsefulNear());
        Assert.Equal((At(2), 0), (ash.Journey.UsefulNear(), birch.Journey.Pack[Tile.Gold]));

        var ticks = Dig(realm, birch, 2);
        if (mode == Mode.Normal)
        {
            Assert.Null(ticks);
            Assert.Equal(9, ash.Journey.Opened!.Holds[Tile.Gold]);
            return;
        }
        Assert.InRange(ticks!.Value / 60.0, ClaimBook.SiegeSlowness, 3 * ClaimBook.SiegeSlowness);
        realm.Act(ash, new Intent());
        Assert.Null(ash.Journey.Opened);
        Assert.Equal((9, 1), (birch.Journey.Pack[Tile.Gold], birch.Journey.Pack[Tile.Chest]));
        Assert.Contains(("birch", new Notice(NoticeKind.Emptied)), told);
        Assert.Contains(("ash", new Notice(NoticeKind.Robbed, "birch")), told);
    }

    [Fact]
    public void Nothing_can_be_put_in_a_chest_that_is_gone_even_with_another_standing_in_its_place()
    {
        var (realm, ash) = Room();
        var birch = Enter(realm, "birch");
        ash.Journey.Pack.Add(Tile.Gold, 3);
        SetDown(realm, ash, 2);
        realm.Open(ash, At(2));
        Dig(realm, birch, 2);
        SetDown(realm, birch, 2);
        realm.PutIn(ash, Tile.Gold, 3);
        Assert.Equal(3, ash.Journey.Pack[Tile.Gold]);
    }

    [Fact]
    public void A_border_never_leaves_half_a_chest_to_strangers()
    {
        var (realm, ash) = Room();
        var birch = Enter(realm, "birch");
        // Ash's land ends between 2 and 3.
        realm.Claims.Place("ash", Any.Middle, 2 - ClaimBook.FirstReach, 200);
        SetDown(realm, ash, 2);
        SetDown(realm, ash, 3);
        Assert.Equal([Tile.Chest, Tile.Chest], Row(realm, 2, 2));

        // Set down as one while the land was wild, both halves are safe once either is claimed.
        realm.Claims.Remove("ash");
        SetDown(realm, ash, 4);
        Assert.Equal([Tile.ChestWest, Tile.ChestEast], Row(realm, 3, 2));
        realm.Open(ash, At(4));
        ash.Journey.Pack.Add(Tile.Gold, 3);
        realm.PutIn(ash, Tile.Gold, 3);
        realm.Claims.Place("ash", Any.Middle, 3 - ClaimBook.FirstReach, 200);
        Assert.Null(realm.Claims.At(Any.Middle, 4));
        realm.Open(birch, At(4));
        Assert.Null(birch.Journey.Opened);
        Assert.Null(Dig(realm, birch, 4));
        realm.Open(ash, At(4));
        Assert.Equal(3, ash.Journey.Opened!.Holds[Tile.Gold]);
    }

    [Fact]
    public void A_chest_shuts_behind_whoever_walks_away_falls_or_leaves_for_another_dimension()
    {
        var (realm, ash) = Room();
        SetDown(realm, ash, 2);
        realm.Open(ash, At(2));
        Walk(realm, ash, 7);
        Assert.NotNull(ash.Journey.Opened);
        Walk(realm, ash, 11);
        Assert.Null(ash.Journey.Opened);
        realm.Open(ash, At(2));
        Assert.Null(ash.Journey.Opened);

        Walk(realm, ash, 4);
        realm.Open(ash, At(2));
        Assert.NotNull(ash.Journey.Opened);
        var elsewhere = new Curtain(Any.Click(Any.Middle, Dimensions.Dial.Air), ash.Journey.Body.Column, realm.Claims);
        ash.Journey.Correct(ash.Journey.Body.State, elsewhere.State);
        realm.TakeOut(ash, Tile.Stone, 1);
        realm.Act(ash, new Intent());
        Assert.Null(ash.Journey.Opened);

        var (other, birch) = Room();
        SetDown(other, birch, 2);
        other.Open(birch, At(2));
        for (var n = 0; n < 60 * 60 && birch.Journey.Fallen <= 0; n++)
        {
            if (n % 120 == 0) other.Loose(BeastKind.Husk, Any.Middle, birch.Journey.Body.X + 1, birch.Journey.Body.Feet);
            other.Act(birch, new Intent());
            other.Step();
        }
        birch.Journey.Pack.Add(Tile.Gold, 1);
        other.PutIn(birch, Tile.Gold, 1);
        Assert.Equal(1, birch.Journey.Pack[Tile.Gold]);
        other.Act(birch, new Intent());
        Assert.Null(birch.Journey.Opened);
    }

    /// <summary>
    /// Three people open, fill, empty, break and set down chests in any order, and drop things and pick them up, on land that
    /// is claimed and given up under them. One has more than they can carry and the others nearly as much. Whatever they do, there is as much of everything afterwards as there was before.
    /// </summary>
    [Theory]
    [InlineData(Mode.Normal)]
    [InlineData(Mode.Hardcore)]
    public void Nothing_is_ever_lost_or_copied(Mode mode) =>
        Gen.Select(Gen.Int[0, 2], Gen.Int[0, 15], Gen.Int[-1, 7], Gen.Int[0, 5], Gen.Int[1, 900]).Array[10, 60].Sample(deeds =>
        {
            Item[] things = [Tile.Stone, Tile.Gold, Good.Hide, new Item(Gear.Pick, Grade.Iron), Tile.Lamp, Tile.Chest];
            var (realm, ash) = Room(mode, at: 2);
            Traveller[] all = [ash, Enter(realm, "birch"), Enter(realm, "cedar")];
            foreach (var thing in things[..5]) ash.Journey.Pack.Add(thing, 1500);
            foreach (var t in all[1..])
            {
                Any.School(t.Journey.Character, CharacterClass.Fighter, (AttributeKind.Strength, Character.MostOfOne));
                foreach (var (thing, count) in things.Zip([90, 90, 300, 20, 100, 8])) t.Journey.Pack.Add(thing, count);
                Assert.InRange(t.Journey.RoomFor(Good.Hide), 1, 300);
            }
            var before = things.Select(Count).ToArray();
            foreach (var (who, deed, x, what, count) in deeds)
            {
                var t = all[who];
                switch (deed)
                {
                    case < 3: realm.Act(t, new Intent { Place = At(x), Holding = Tile.Chest }); break;
                    case < 5: realm.Open(t, At(x)); break;
                    case < 8: realm.PutIn(t, things[what], count); break;
                    case 8: realm.TakeOut(t, things[what], count); break;
                    case < 11: Dig(realm, t, x); break;
                    case 11: realm.Drop(t, things[what], count); break;
                    case < 15: realm.PickUp(t); break;
                    default:
                        if (realm.Claims.Of(t.Name) is null) realm.Claims.Place(t.Name, Any.Middle, x + 10 * (what - 2), 200);
                        else realm.Claims.Remove(t.Name);
                        break;
                }
                Assert.Equal(before, things.Select(Count));
                Assert.All(all[1..], o => Assert.InRange(o.Journey.Pack.Weight, 0, o.Journey.Character.Carries));
                // Every half has its other half, and whatever is kept is kept in a chest that stands.
                var row = Row(realm, -3, 14);
                for (var n = 0; n < row.Length; n++) if (row[n].OtherHalf() is { } off) Assert.Equal(-off, row[n + off].OtherHalf());
                foreach (var chest in realm.Chests.Filled)
                {
                    Assert.True(chest.PlacesUsed <= chest.Places);
                    Assert.Equal(chest.IsDouble ? Tile.ChestWest : Tile.Chest, realm.Lands.At(chest.Dimension, chest.X)[chest.Row]);
                }
            }
            var back = Again(realm);
            Assert.Equal(realm.Chests.Filled.OrderBy(c => c.X).Select(Describe), back.Chests.Filled.OrderBy(c => c.X).Select(Describe));

            long Count(Item item) => all.Sum(t => (long)t.Journey.Pack[item]) + realm.Chests.Filled.Sum(c => (long)c.Holds.GetValueOrDefault(item))
                + Any.Lying(realm, item) + (item == Tile.Chest ? Row(realm, -3, 14).Count(tile => tile.IsChest()) : 0);
        }, iter: 150);

    [Fact]
    public void A_save_that_fills_a_chest_that_isnt_there_is_refused()
    {
        foreach (var (stands, isSound) in new[] { (Tile.Chest, true), (Tile.ChestWest, false), (Tile.ChestEast, false), (Tile.Air, false) })
        {
            var realm = Any.NewRealm();
            realm.Edits.Record(Any.Middle, 5, 250, stands);
            realm.Chests.At(Any.Middle, 5, 250, Tile.Chest).Add(Tile.Gold, 1);
            if (isSound) Assert.Single(Again(realm).Chests.Filled);
            else Assert.Throws<InvalidDataException>(() => Again(realm));
        }
    }

    private static string Describe(Chest c) => $"{c.Dimension} {c.X} {c.Row} {c.IsDouble} {string.Join(',', c.List)}";

    private static Spot At(int x) => new(x, Floor - 1);

    private static Tile[] Row(Realm realm, int from, int count) => [.. Enumerable.Range(from, count).Select(x => realm.Lands.At(Any.Middle, x)[Floor - 1])];

    private static Realm Again(Realm realm)
    {
        var to = new MemoryStream();
        SavedRealm.Write(to, realm);
        to.Position = 0;
        return SavedRealm.Read(to);
    }

    /// <summary>A long level floor, and someone in it with eight chests to set down.</summary>
    private static (Realm Realm, Traveller Ash) Room(Mode mode = Mode.Normal, int at = 3)
    {
        var realm = Any.NewRealm(x: at, mode: mode);
        for (var x = -12; x < 24; x++)
        {
            for (var row = Floor - 6; row < Floor; row++) realm.Edits.Record(Any.Middle, x, row, Tile.Air);
            realm.Edits.Record(Any.Middle, x, Floor, Tile.Stone);
        }
        var ash = Enter(realm, "ash");
        ash.Journey.Pack.Add(Tile.Chest, 8);
        return (realm, ash);
    }

    private static Traveller Enter(Realm realm, string name)
    {
        var t = Any.Enter(realm, name);
        t.Journey.Body.State = t.Journey.Body.State with { Feet = Floor, SpeedY = 0, Grounded = true };
        return t;
    }

    private static void SetDown(Realm realm, Traveller t, int x)
    {
        Assert.True(t.Journey.CanPlace(At(x), Tile.Chest), $"at {x}");
        realm.Act(t, new Intent { Place = At(x), Holding = Tile.Chest });
    }

    /// <summary>Returns how many ticks it took, or null if it couldn't be done.</summary>
    private static int? Dig(Realm realm, Traveller t, int x)
    {
        if (!t.Journey.CanDig(At(x)) || !t.Journey.TileAt(x, Floor - 1).IsChest()) return null;
        for (var n = 1; ; n++)
        {
            Assert.True(n < 60 * 60);
            realm.Act(t, new Intent { Dig = At(x) });
            if (!t.Journey.TileAt(x, Floor - 1).IsChest()) return n;
        }
    }

    private static void Walk(Realm realm, Traveller t, double to)
    {
        for (var n = 0; n < 600 && Math.Abs(to - t.Journey.Body.X) > 0.3; n++) realm.Act(t, new Intent { Walk = Math.Sign(to - t.Journey.Body.X) });
        for (var n = 0; n < 20; n++) realm.Act(t, new Intent());
    }
}
