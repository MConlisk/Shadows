using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Net.Tests;

public class VendorTests
{
    /// <summary>A box to live in on somebody's own land, with a door in it, a lamp and a claim stone, and them inside.</summary>
    private static Guest AtHome(Table table)
    {
        var ash = table.Seat("ash");
        table.Run(40);
        var (realm, body) = (table.Realm, table["ash"].Journey.Body);
        var (x, floor) = (body.Column, (int)Math.Round(body.Feet));
        for (var dx = -6; dx <= 6; dx++)
            for (var up = -1; up <= 6; up++)
                realm.Lands.Change(Table.Middle, x + dx, floor - 1 - up, up is -1 or 6 || (Math.Abs(dx) == 6 && (dx < 0 || up > 2)) ? Tile.Wood : dx == 6 ? Tile.Door : dx == -3 && up == 3 ? Tile.Lamp : Tile.Air);
        Assert.Equal(ClaimOutcome.Granted, realm.Claims.Place("ash", Table.Middle, x - 5, floor - 1));
        realm.Lands.Change(Table.Middle, x - 5, floor - 1, Tile.ClaimStone);
        table.Run(5);
        return ash;
    }

    [Fact]
    public void A_vendor_and_what_they_have_reach_the_screen_and_so_does_what_somebody_buys()
    {
        using var table = new Table();
        var ash = AtHome(table);
        var vendor = table.Realm.Invite(VendorKind.Prospector, Table.Middle)!;
        table["ash"].Journey.Pack.Add(vendor.Deals[2].Takes, vendor.Deals[2].Price);
        table.Run(5);
        var seen = Assert.Single(ash.Others, o => o.Vendor is not null);
        Assert.Equal((VendorKind.Prospector, vendor.Name, vendor.Visit, Looks.Of(vendor.Name)), (seen.Vendor, seen.Name, seen.Id, seen.Looks));
        Assert.Null(ash.Stall);
        var visit = vendor.Visit;
        ash.Hail(visit);
        table.Run(3);
        Assert.Equal(vendor.Deals, ash.Stall!.Deals.Select(d => d.Deal));
        var stall = ash.Stall;
        // Asking again for the one already at hand changes nothing, even before the host says anything.
        ash.Hail(visit);
        Assert.Same(stall, ash.Stall);
        table.Run(3);
        Assert.Same(stall, ash.Stall);
        var had = ash.Stall.Deals[2].Left;
        ash.Barter(2);
        table.Run(3);
        Assert.Equal((had - 1, vendor.Deals[2].Count), (ash.Stall!.Deals[2].Left, ash.Journey!.Pack[vendor.Deals[2].Gives]));
        // Turned from, they have nothing more to say, and neither has whoever has gone.
        ash.Hail(null);
        Assert.Null(ash.Stall);
        table.Run(3);
        ash.Hail(vendor.Visit);
        table.Run(3);
        Assert.NotNull(ash.Stall);
        vendor.Stays = 0;
        table.Run(3);
        Assert.Null(ash.Stall);
        Assert.DoesNotContain(ash.Others, o => o.Vendor is not null);
    }

    /// <summary>There is a place on every one, which is nobody's business but theirs who have it.</summary>
    [Fact]
    public void What_is_on_a_sealed_card_is_told_to_whoever_has_it_and_nobody_else()
    {
        using var table = new Table();
        var ash = AtHome(table);
        var birch = table.Seat("birch");
        table.Run(20);
        var on = new SealedCard(new Card(DimensionId.Bottom, 77, 301), "ash");
        var made = table.Realm.Sealed.Make(on)!.Value;
        table["ash"].Journey.Pack.Add(made);
        table.Run(5);
        Assert.Equal((on, null), (ash.Sealed[made], birch.Sealed[made]));
        table.Realm.Drop(table["ash"], made, 1);
        table["birch"].Journey.Body.State = table["ash"].Journey.Body.State;
        table.Run(5);
        Assert.Null(birch.Sealed[made]);
        birch.PickUp();
        table.Run(5);
        Assert.Equal((on, 1), (birch.Sealed[made], birch.Journey!.Pack[made]));
        birch.Unseal(made);
        table.Run(5);
        Assert.Equal((on.Card, 0), (Assert.Single(birch.Journey.Deck.Taken), birch.Journey.Pack[made]));

        // Another with the same number is another card.
        var other = on with { Maker = "elm" };
        Assert.True(table.Realm.Sealed.Restore(made.AsSealed!.Value, other));
        table["birch"].Journey.Pack.Add(made);
        table.Run(5);
        Assert.Equal(other, birch.Sealed[made]);
    }

    /// <summary>An insurance card, and what it covers, reach whoever has it, and a rebuild reaches everybody who can see it.</summary>
    [Fact]
    public void What_is_on_an_insurance_card_reaches_its_holder_and_a_rebuild_reaches_everybody()
    {
        using var table = new Table();
        var ash = AtHome(table);
        var birch = table.Seat("birch", () => 5);
        table.Run(20);
        var (realm, lands) = (table.Realm, table.Realm.Lands);
        var body = table["ash"].Journey.Body;
        var (x, floor) = (body.Column, (int)Math.Round(body.Feet));
        var squares = (from dx in Enumerable.Range(-6, 13)
            from up in Enumerable.Range(-1, 8)
            let row = floor - 1 - up
            let tile = up is -1 or 6 || (Math.Abs(dx) == 6 && (dx < 0 || up > 2)) ? Tile.Wood : dx == 6 ? Tile.Door : dx == -3 && up == 3 ? Tile.Lamp : Tile.Air
            select (At: new Spot(Land.Around(x + dx), row), Tile: tile)).ToList();
        var corner = lands.BuildingsIn(Table.Middle).OrderByDescending(b => b.Placed.Count()).First().Corner;
        var card = realm.Policies.Make(new Policy("ash", Table.Middle, corner, new BuildingShape(squares, [])))!.Value;
        table["ash"].Journey.Pack.Add(card, 1);
        table.Run(30);
        var on = ash.Policies[card];
        Assert.NotNull(on);
        Assert.Equal(("ash", corner), (on.Holder, on.At));
        Assert.True(System.Linq.Enumerable.SequenceEqual(squares, on.Shape.Squares));
        Assert.Null(birch.Policies[card]);
        var whole = Seen(lands);

        // A wall taken out is put back for everybody, and not only for the host.
        lands.Change(Table.Middle, x - 6, floor - 3, Tile.Air);
        lands.Change(Table.Middle, x + 6, floor - 5, Tile.Air);
        table.Run(30);
        Assert.Equal(Seen(lands), Seen(ash.Lands!));
        var stone = Land.Around(x - 5);
        table["ash"].Journey.Curtain.Jump(Table.Middle, stone);
        table["ash"].Journey.Body.State = new BodyState(stone + 0.5, floor, 0, 0, true, 1);
        table.Run(60);
        Assert.Contains(Mend.On(ash.Journey!.AtStone!, ash.Lands!, ash.Policies, "ash", ash.Journey.Pack), m => m.IsInsured && m.Card == card);
        ash.Mend(corner);
        table.Run(60);
        Assert.Equal(whole, Seen(lands));
        Assert.Equal(Seen(lands), Seen(ash.Lands!));
        Assert.Equal(Seen(lands), Seen(birch.Lands!));
        Assert.Equal((0, 0), (table["ash"].Journey.Pack[card], ash.Journey!.Pack[card]));
        Assert.Null(realm.Policies[card]);

        static string Seen(Lands lands) => string.Join(' ', Enumerable.Range(-40, 100).SelectMany(i => lands.At(Table.Middle, i) is var c ? Enumerable.Range(0, Column.Height).Select(r => $"{c[r]}{(c.IsWorn(r) ? "w" : "")}{c.FittingAt(r).Code}") : []));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_end_of_a_round_reaches_everybody_at_once_and_whoever_comes_after_it(bool isBeaten)
    {
        using var table = new Table();
        var (ash, birch) = (table.Seat("ash"), table.Seat("birch", () => 6));
        var logged = new List<string>();
        table.Host.Logged += logged.Add;
        table.Run(60);
        Assert.Equal((1, 1), (ash.Rounds.Now, birch.Rounds.Now));
        table.Realm.DarknessKept = isBeaten ? new DarknessState(new(30, 30), 1e-9) : new DarknessState(new(Blight.Most, Blight.Most), 1);
        table.Run(1);
        if (isBeaten) table.Realm.HurtHeart(5, "ash");
        table.Run(30);
        Assert.Equal(isBeaten ? new Rounds(1, 0, Outcome.Beaten, "ash") : new Rounds(0, 1, Outcome.Taken, ""), table.Realm.Rounds);
        Assert.Equal((table.Realm.Rounds, table.Realm.Rounds), (ash.Rounds, birch.Rounds));
        Assert.Equal((!isBeaten, !isBeaten), (ash.Journey!.Fallen > 0, birch.Journey!.Fallen > 0));
        Assert.Equal((true, true, !isBeaten), (ash.Lands!.Blight.IsEbbing, birch.Lands!.Blight.IsEbbing, birch.Lands.Blight.IsWaste));
        Assert.Single(logged, l => l.Contains("drawing back"));
        var cedar = table.Seat("cedar");
        table.Run(60 * 8);
        Assert.Equal((GuestState.Inside, table.Realm.Rounds), (cedar.State, cedar.Rounds));
        foreach (var guest in new[] { ash, birch, cedar })
        {
            Assert.Equal((false, isBeaten, !isBeaten), (guest.Lands!.Blight.IsEbbing, guest.Lands.Blight.IsCleared, guest.Lands.Blight.IsWaste));
            Assert.True(guest.Journey!.Fallen <= 0);
        }
        // And everybody can go on.
        var x = birch.Journey!.Body.X;
        table.Run(120, (_, n) => new() { Walk = 1, Jump = n % 40 == 0 });
        Assert.NotEqual(x, birch.Journey.Body.X, 1.0);
    }

    /// <summary>A guest works out for themselves what is left of something. It had better be what the host has.</summary>
    [Fact]
    public void Everybody_near_sees_the_same_of_what_has_worn_down_and_of_what_is_mended()
    {
        using var table = new Table();
        var (ash, birch) = (table.Seat("ash"), table.Seat("birch", () => 5));
        table.Run(30);
        var lands = table.Realm.Lands;
        var ground = lands.At(Table.Middle, 12).Surface;
        for (var x = 6; x <= 20; x++) for (var row = ground - 8; row <= ground; row++) lands.Change(Table.Middle, x, row, x is 6 or 20 || row == ground - 8 || row == ground ? Tile.Wood : Tile.Air);
        for (var row = ground - 7; row < ground; row++) lands.Fit(Table.Middle, 16, row, Fitting.Of(Part.WallTrack, hasWire: false, hasWall: true));
        lands.Build(MachineKind.Platform, Table.Middle, new Spot(16, ground - 3), [((0, 0), Tile.Platform), ((1, 0), Tile.Platform)]);
        lands.Change(Table.Middle, 12, ground - 1, Tile.ClaimStone);
        Assert.Equal(ClaimOutcome.Granted, table.Realm.Claims.Place("ash", Table.Middle, 12, ground - 1));
        var me = table["ash"].Journey;
        me.Pack.Add(Tile.Wood, 90);
        me.Pack.Add(Tile.Stone, 90);
        table.Run(30);
        var (whole, number) = (Seen(lands), Assert.Single(ash.Lands!.Machines.All).Number);
        for (var step = 1; step <= 4; step++)
        {
            table.Realm.DarknessKept = new DarknessState(new(95, 95), 1e-9);
            table.Run(1);
            Assert.True(table.Realm.HurtHeart(5, "ash"));
            // All the way back, so that there is nothing on its way that would show in the ore.
            table.Realm.DarknessKept = new DarknessState(new(0, 0), 1);
            table.Run(30);
            Same();
            Assert.Equal((step < 2 ? 1 : 0, step < 2 ? 1 : 0), (ash.Lands.Machines.All.Count(), birch.Lands!.Machines.All.Count()));
            Assert.Equal((step, 1), (Assert.Single(Mend.On(ash.Claims.StrongholdOf("ash")!, ash.Lands)).Step, Mend.On(birch.Claims.StrongholdOf("ash")!, birch.Lands).Count));
        }
        me.Curtain.Jump(Table.Middle, 11);
        me.Body.State = new BodyState(11.5, ground, 0, 0, true, 1);
        table.Run(60);
        ash.Mend(Mend.On(ash.Journey!.AtStone!, ash.Lands)[0].At);
        table.Run(30);
        Same();
        Assert.Equal(whole, Seen(birch.Lands!));
        Assert.True(Assert.Single(birch.Lands!.Machines.All).Number > number);
        Assert.True(table.Realm.Here.Single(t => t.Name == "ash").Journey.Pack[Tile.Wood] is < 90 and var left && left == ash.Journey.Pack[Tile.Wood]);

        void Same()
        {
            Assert.Equal(Seen(lands), Seen(ash.Lands!));
            Assert.Equal(Seen(lands), Seen(birch.Lands!));
        }

        static string Seen(Lands lands) => string.Join(' ', Enumerable.Range(-30, 80).SelectMany(x => lands.At(Table.Middle, x) is var c ? Enumerable.Range(0, Column.Height).Select(r => $"{(byte)c[r]}{(c.IsWorn(r) ? "w" : "")}{c.FittingAt(r).Code}") : []));
    }
}
