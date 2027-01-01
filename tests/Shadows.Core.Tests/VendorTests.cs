using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Xunit.Abstractions;

namespace Shadows.Core.Tests;

public class VendorTests(ITestOutputHelper output)
{
    private const double Tick = 1 / 60.0;

    /// <summary>A house of their own for somebody, on their own land, with a door in it and a lamp.</summary>
    private static (Realm Realm, Traveller Who, int X, int Floor) Home(ulong seed = Realm.Universe, Mode mode = Mode.Normal, DimensionId? land = null)
    {
        var at = land ?? Any.Middle;
        var realm = new Realm(seed, random: new Random(7), mode: mode) { Arrivals = (at, 0) };
        var x = House.LevelGround(realm.Lands, at);
        var ash = Any.Enter(realm, "ash");
        var floor = House.Build(realm.Lands, at, x);
        Assert.Equal(ClaimOutcome.Granted, realm.Claims.Place("ash", at, x + 11, floor - 1));
        for (var up = 1; up <= 3; up++) realm.Lands.Change(at, x + 1, floor - up, Tile.Door);
        realm.Lands.Change(at, x + 8, floor - 5, Tile.Lamp);
        Send(ash, x + 14, floor, at);
        return (realm, ash, x, floor);
    }

    private static void Send(Traveller who, int x, double feet, DimensionId? id = null)
    {
        who.Journey.Curtain.Jump(id ?? Any.Middle, x);
        who.Journey.Body.State = new BodyState(x + 0.5, feet, 0, 0, true, 1);
    }

    private static Lodging[] Rooms(Realm realm) => [.. realm.Claims.Strongholds.SelectMany(l => Lodging.On(l, realm.Lands, realm.Edits))];

    /// <summary>Has only the vendors get older, since a whole world takes longer to.</summary>
    private static void Pass(Realm realm, double seconds)
    {
        for (var n = 0; n < seconds; n++) realm.Wanderers.Step(1);
    }

    [Fact]
    public void A_house_with_a_door_and_a_lamp_on_claimed_land_is_a_room_and_nothing_less_is()
    {
        var (realm, _, x, floor) = Home();
        var room = Assert.Single(Rooms(realm));
        Assert.True(realm.Lands.At(Any.Middle, room.Stand.X)[room.Stand.Row + 1].IsSolid());
        Assert.Equal(floor - 1, room.Stand.Row);

        foreach (var (at, row, tile) in new[] { (x + 1, floor - 2, Tile.Air), (x + 8, floor - 5, Tile.Air), (x + 20, floor - 4, Tile.Air), (x + 5, floor - 1, Tile.Water) })
        {
            var was = realm.Lands.At(Any.Middle, at)[row];
            realm.Lands.Change(Any.Middle, at, row, tile);
            Assert.Empty(Rooms(realm));
            realm.Lands.Change(Any.Middle, at, row, was);
            Assert.Single(Rooms(realm));
        }
        realm.Claims.Remove("ash");
        Assert.Empty(Rooms(realm));
    }

    [Fact]
    public void A_room_across_the_seam_is_one_room_and_stands_near_the_middle()
    {
        var realm = Any.NewRealm();
        Any.Enter(realm, "ash");
        var (id, lands) = (Any.Middle, realm.Lands);
        for (var x = -6; x <= 6; x++)
            for (var row = 240; row <= 249; row++)
                lands.Change(id, x, row, x is -6 or 6 || row is 240 or 249 ? Tile.Wood : Tile.Air);
        for (var row = 245; row <= 247; row++) lands.Change(id, -6, row, Tile.Door);
        lands.Change(id, 1, 243, Tile.Lamp);
        Assert.Equal(ClaimOutcome.Granted, realm.Claims.Place("ash", id, 0, 249));
        var room = Assert.Single(Rooms(realm));
        Assert.InRange(Math.Abs(Land.Between(0, room.Stand.X)), 0, 2);
        Assert.True(room.Holds(new Spot(0, 248)));
        Assert.True(room.Holds(new Spot(Land.Around(-1), 248)));
    }

    [Fact]
    public void A_cupboard_is_no_room_and_a_wall_down_the_middle_with_a_door_in_it_makes_two()
    {
        var (realm, _, x, floor) = Home();
        for (var row = floor - 7; row < floor; row++) realm.Lands.Change(Any.Middle, x + 3, row, Tile.Wood);
        for (var up = 1; up <= 3; up++) realm.Lands.Change(Any.Middle, x + 3, floor - up, Tile.Door);
        // Only the wide side of it is.
        Assert.True(Assert.Single(Rooms(realm)).Stand.X > x + 3);
        for (var row = floor - 8; row < floor; row++)
        {
            if (row >= floor - 7) realm.Lands.Change(Any.Middle, x + 3, row, Tile.Air);
            realm.Lands.Change(Any.Middle, x + 10, row, row >= floor - 3 ? Tile.Door : Tile.Wood);
        }
        Assert.Single(Rooms(realm));
        realm.Lands.Change(Any.Middle, x + 14, floor - 5, Tile.Lamp);
        Assert.Equal(2, Rooms(realm).Length);
    }

    /// <summary>The whole of what was asked for: they come if there is a place for them, stay a couple of hours, and are gone.</summary>
    [Fact]
    public void Somebody_comes_to_stay_sooner_or_later_and_goes_after_a_couple_of_hours()
    {
        var (waits, stays, kinds) = (new List<double>(), new List<double>(), new List<VendorKind>());
        foreach (var seed in new ulong[] { 1, 2, 3 })
        {
            var (realm, _, _, _) = Home(seed);
            var (since, was) = (0, (Vendor?)null);
            for (var second = 0; second < 60 * 60 * 20; second++)
            {
                Pass(realm, 1);
                var here = realm.Vendors.SingleOrDefault(v => v.Dimension == Any.Middle);
                if (here == was) continue;
                (was is null ? waits : stays).Add(second - since);
                if (here is not null) kinds.Add(here.Kind);
                (since, was) = (second, here);
            }
        }
        output.WriteLine($"waits {string.Join(' ', waits.Select(w => $"{w / 60:0}"))} minutes, stays {string.Join(' ', stays.Select(w => $"{w / 60:0}"))}");
        Assert.All(stays, s => Assert.InRange(s, 100 * 60 - 1, 140 * 60 + 1));
        Assert.InRange(waits.Average(), 8 * 60, 40 * 60);
        Assert.True(kinds.Distinct().Count() >= 4 && kinds.Contains(VendorKind.Cryptographer));
    }

    [Fact]
    public void Somebody_whose_room_is_broken_into_is_off_at_once()
    {
        var (realm, _, x, floor) = Home();
        Assert.NotNull(realm.Invite(VendorKind.Tinker, Any.Middle));
        Assert.Null(realm.Invite(VendorKind.Trapper, Any.Middle));
        Pass(realm, 60);
        Assert.Single(realm.Vendors, v => v.Dimension == Any.Middle);
        realm.Lands.Change(Any.Middle, x + 20, floor - 4, Tile.Air);
        Pass(realm, 21);
        Assert.DoesNotContain(realm.Vendors, v => v.Dimension == Any.Middle);
    }

    /// <summary>Somebody new is likely to build in the land they begin in. Only the town itself is where they just pass through.</summary>
    [Fact]
    public void A_house_out_of_town_in_the_land_the_town_is_in_has_one_to_stay_like_any_other()
    {
        var (realm, _, x, floor) = Home(land: Town.Dimension);
        Vendor[] Staying() => [.. realm.Vendors.Where(v => !realm.Town.Covers(v.Dimension, v.At.X))];
        var most = 0;
        for (var second = 0; second < 60 * 60 * 6; second += 20)
        {
            Pass(realm, 20);
            most = Math.Max(most, Staying().Length);
        }
        Assert.Equal(1, most);
        for (var waited = 0; Staying().Length == 0; waited += 20)
        {
            Assert.InRange(waited, 0, 60 * 60 * 6);
            Pass(realm, 20);
        }
        realm.Lands.Change(Town.Dimension, x + 20, floor - 4, Tile.Air);
        Pass(realm, 21);
        Assert.Empty(Staying());
    }

    [Fact]
    public void Now_and_then_one_passes_through_the_town_and_is_soon_gone()
    {
        var realm = Any.NewRealm();
        var (seen, here) = (new HashSet<int>(), 0);
        for (var second = 0; second < 60 * 60 * 10; second++)
        {
            Pass(realm, 1);
            here += realm.Vendors.Count;
            foreach (var vendor in realm.Vendors)
            {
                seen.Add(vendor.Visit);
                Assert.True(realm.Town.Covers(vendor.Dimension, vendor.At.X));
                Assert.True(realm.Lands.At(vendor.Dimension, vendor.At.X)[vendor.At.Row] == Tile.Air && realm.Lands.At(vendor.Dimension, vendor.At.X)[vendor.At.Row + 1].IsSolid());
            }
        }
        Assert.InRange(seen.Count, 12, 25);
        Assert.InRange(here / (60 * 60 * 10.0), 0.1, 0.4);
    }

    /// <summary>All that is left to chance follows from the seed of the world.</summary>
    [Fact]
    public void The_same_world_has_the_same_people_come_by_and_another_has_others()
    {
        static string Diary(ulong seed)
        {
            var (realm, _, _, _) = Home(seed);
            var diary = new List<string>();
            for (var n = 0; n < 60 * 60 * 6; n += 20)
            {
                Pass(realm, 20);
                diary.AddRange(realm.Vendors.Select(v => $"{v.Visit} {v.Kind} {v.Name} {v.Fee} {string.Join(',', v.Deals)}"));
            }
            return string.Join('\n', diary);
        }
        Assert.Equal(Diary(11), Diary(11));
        Assert.NotEqual(Diary(11), Diary(12));
    }

    /// <summary>However many rooms there are, no more than one of each kind that stays is ever in them.</summary>
    [Fact]
    public void A_sixth_room_never_brings_a_sixth_vendor()
    {
        var (realm, _, x, floor) = Home();
        realm.Claims.Grow("ash", 60);
        for (var n = 0; n < 5; n++)
        {
            var (rx, top) = (x - 12 + n * 8, floor + 10);
            for (var c = -2; c <= 6; c++) for (var r = -1; r <= 5; r++) realm.Lands.Change(Any.Middle, rx + c, top + r, Tile.Brick);
            for (var c = 0; c < 6; c++) for (var r = 0; r < 5; r++) realm.Lands.Change(Any.Middle, rx + c, top + r, Tile.Air);
            realm.Lands.Change(Any.Middle, rx, top, Tile.Lamp);
            realm.Lands.Change(Any.Middle, rx - 1, top + 2, Tile.Door);
        }
        Assert.Equal(6, Rooms(realm).Length);
        foreach (var kind in new[] { VendorKind.Cryptographer, VendorKind.Prospector, VendorKind.Trapper, VendorKind.Gardener, VendorKind.Tinker })
            Assert.NotNull(realm.Invite(kind, Any.Middle));
        Assert.Equal(5, realm.Vendors.Count(v => v.Dimension == Any.Middle));
        // Nobody leaves while the one room left over is looked at, again and again.
        realm.Wanderers.State = realm.Wanderers.State with { Here = [.. realm.Wanderers.State.Here.Select(v => v with { Stays = 1e6 })] };
        for (var n = 0; n < 600; n++) realm.Wanderers.Step(20);
        Assert.Equal(5, realm.Vendors.Count(v => v.Dimension == Any.Middle));
        Assert.Equal(5, realm.Vendors.Where(v => v.Dimension == Any.Middle).Select(v => v.Kind).Distinct().Count());
    }

    [Fact]
    public void Everything_anybody_deals_in_is_something_and_no_deal_is_a_way_to_make_something_of_nothing()
    {
        Gen.Select(Gen.ULong, Gen.Enum<VendorKind>(), Gen.Int[0, 5000]).Sample((seed, kind, visit) =>
        {
            var vendor = new Vendor(seed, kind, visit, Any.Middle, new Spot(1, 1), 60);
            Assert.Equal(kind is VendorKind.Cryptographer or VendorKind.Appraiser or VendorKind.Salesman ? 0 : 4, vendor.Deals.Distinct().Count());
            Assert.All(vendor.Deals, d => Assert.True(Item.TryRead(d.Gives.Code, out _) && Item.TryRead(d.Takes.Code, out _) && d.Gives != d.Takes && d.Takes == Good.Money && d is { Count: > 0, Price: > 0 }));
            Assert.All(vendor.Left, n => Assert.InRange(n, 2, 5));
            Assert.True(vendor.Name.Length is > 0 and <= Realm.LongestName && vendor.Fee.Count > 0 && vendor.Fee.What == Good.Money);
        });
        // Round and round between any of them, nobody ends up with more than they began with of what they began with.
        var deals = Enum.GetValues<VendorKind>().SelectMany(k => Enumerable.Range(0, 60).SelectMany(v => Wares.Of(1, k, v))).Distinct().ToArray();
        var worth = deals.SelectMany(d => new[] { d.Gives, d.Takes }).Distinct().ToDictionary(i => i, i => 1.0);
        foreach (var start in worth.Keys.ToArray())
        {
            var most = worth.Keys.ToDictionary(i => i, i => i == start ? 1.0 : 0);
            for (var n = 0; n < 12; n++) foreach (var d in deals) most[d.Gives] = Math.Max(most[d.Gives], most[d.Takes] * d.Count / d.Price);
            Assert.True(most[start] <= 1.0001, $"{start.Code} comes back {most[start]:0.00} times over");
        }
    }

    [Fact]
    public void A_deal_takes_the_one_thing_and_gives_the_other_for_as_long_as_there_is_any()
    {
        var (realm, ash, _, _) = Home();
        var vendor = realm.Invite(VendorKind.Prospector, Any.Middle)!;
        var (deal, left) = (vendor.Deals[1], vendor.Left[1]);
        var before = 10 * deal.Price;
        ash.Journey.Pack.Add(deal.Takes, before);
        realm.Barter(ash, 1);
        Assert.Equal(before, ash.Journey.Pack[deal.Takes]);
        realm.Hail(ash, vendor.Visit);
        for (var n = 0; n < 9; n++) realm.Barter(ash, 1);
        realm.Barter(ash, 9);
        realm.Barter(ash, -1);
        Assert.Equal(before - left * deal.Price, ash.Journey.Pack[deal.Takes]);
        Assert.Equal(left * deal.Count, ash.Journey.Pack[deal.Gives] + Any.Lying(realm, deal.Gives));
        Assert.Equal(0, vendor.Left[1]);
        // Having walked off, there is nobody to deal with.
        Send(ash, 900, 100);
        realm.Barter(ash, 0);
        realm.Step();
        Assert.Null(ash.Hailed);
    }

    /// <summary>The only way there is to give somebody a card.</summary>
    [Fact]
    public void A_cryptographer_seals_a_copy_of_a_card_and_whoever_has_it_can_put_it_in_their_deck()
    {
        var (realm, ash, x, floor) = Home();
        var told = new List<Notice>();
        realm.Told += (_, notice) => told.Add(notice);
        realm.Snap(ash);
        var card = ash.Journey.Deck.All[^1];
        var tinker = realm.Invite(VendorKind.Tinker, Any.Middle)!;
        realm.Hail(ash, tinker.Visit);
        ash.Journey.Pack.Replace(Enum.GetValues<Good>().Select(g => ((Item)g, 12)).Concat([(Tile.Silver, 6), (Tile.Iron, 7), (Tile.Copper, 15)]));
        realm.Seal(ash, 1);
        Assert.Empty(realm.Sealed.All);

        realm.Wanderers.State = realm.Wanderers.State with { Here = [] };
        var vendor = realm.Invite(VendorKind.Cryptographer, Any.Middle)!;
        realm.Hail(ash, vendor.Visit);
        var had = ash.Journey.Pack[vendor.Fee.What];
        realm.Seal(ash, 0); // Everybody has that one.
        realm.Seal(ash, 7);
        Assert.Equal(had, ash.Journey.Pack[vendor.Fee.What]);
        realm.Seal(ash, 1);
        Assert.Equal(had - vendor.Fee.Count, ash.Journey.Pack[vendor.Fee.What]);
        var made = Assert.Single(ash.Journey.Pack.Counts.Keys, i => i.AsSealed is not null);
        Assert.Equal(new SealedCard(card, "ash"), realm.Sealed[made]);
        Assert.Contains(card, ash.Journey.Deck.All);

        // Dropped by one, saved and loaded, and picked up by another.
        realm.Drop(ash, made, 1);
        using var stream = new MemoryStream();
        SavedRealm.Write(stream, realm);
        stream.Position = 0;
        var back = SavedRealm.Read(stream);
        Assert.Equal(realm.Wanderers.State.Here.Select(v => (v.Kind, v.Visit, v.At, v.Stays)), back.Wanderers.State.Here.Select(v => (v.Kind, v.Visit, v.At, v.Stays)));
        var birch = Any.Enter(back, "birch");
        Send(birch, x + 14, floor);
        back.PickUp(birch);
        Assert.Equal(1, birch.Journey.Pack[made]);
        back.Unseal(birch, made);
        back.Unseal(birch, made);
        Assert.Equal(card, Assert.Single(birch.Journey.Deck.Taken));
        Assert.Equal(0, birch.Journey.Pack[made]);
        Assert.Empty(back.Sealed.All);
    }

    [Fact]
    public void A_sealed_card_waits_for_a_deck_with_room_in_it()
    {
        var realm = Any.NewRealm();
        var ash = Any.Enter(realm, "ash");
        for (var n = 0; n < Deck.Most; n++) realm.Snap(ash);
        var made = realm.Sealed.Make(new(new Card(DimensionId.Bottom, 5, 300), "birch"))!.Value;
        ash.Journey.Pack.Add(made);
        realm.Unseal(ash, made);
        Assert.Equal(1, ash.Journey.Pack[made]);
        realm.Discard(ash, 3);
        realm.Unseal(ash, made);
        Assert.Equal((0, Deck.Most), (ash.Journey.Pack[made], ash.Journey.Deck.All.Count));
    }

    [Fact]
    public void A_save_with_a_sealed_card_that_nothing_is_on_is_refused()
    {
        var realm = Any.NewRealm();
        var ash = Any.Enter(realm, "ash");
        var made = realm.Sealed.Make(new(new Card(DimensionId.Bottom, 5, 300), "birch"))!.Value;
        ash.Journey.Pack.Add(made);
        realm.Sealed.Spend(made);
        using var stream = new MemoryStream();
        SavedRealm.Write(stream, realm);
        stream.Position = 0;
        Assert.Throws<InvalidDataException>(() => SavedRealm.Read(stream));
    }

    [Fact]
    public void Setting_down_a_claim_stone_makes_a_card_of_home()
    {
        var realm = Any.NewRealm(x: 700);
        var ash = Any.Enter(realm, "ash");
        for (var n = 0; n < 30; n++) realm.Act(ash, new Intent());
        var beside = new Spot(ash.Journey.Body.Column + 2, 0);
        beside = beside with { Row = ash.Journey.ColumnAt(beside.X).Surface - 1 };
        for (var again = 0; again < 2; again++)
        {
            realm.Act(ash, new Intent { Place = beside, Holding = Tile.ClaimStone });
            var home = realm.Claims.Of("ash")!;
            Assert.Equal(new Card(home.Dimension, home.X, home.Row), Assert.Single(ash.Journey.Deck.Taken));
            realm.Claims.Remove("ash");
            realm.Lands.Change(Any.Middle, beside.X, beside.Row, Tile.Air);
        }
    }
}
