using Shadows.Core.Dimensions;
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
        ash.Hail(vendor.Visit);
        table.Run(3);
        Assert.Equal(vendor.Deals, ash.Stall!.Deals.Select(d => d.Deal));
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_end_reaches_everybody_at_once_and_whoever_comes_after_it(bool isWon)
    {
        using var table = new Table();
        var (ash, birch) = (table.Seat("ash"), table.Seat("birch", () => 6));
        Intent Walk(Guest guest, int n) => new() { Walk = 1, Jump = n % 40 == 0 };
        table.Run(60, Walk);
        Assert.False(ash.Ending.IsOver || birch.Ending.IsOver);
        table.Realm.DarknessKept = isWon ? new DarknessState(30, 1e-9) : new DarknessState(Blight.Most, 1);
        if (isWon) table.Realm.HurtHeart(5, "ash");
        table.Run(60, Walk);
        Assert.Equal((isWon ? Outcome.Won : Outcome.Lost, isWon ? "ash" : ""), (table.Realm.Ending.How, table.Realm.Ending.Who));
        Assert.Equal((table.Realm.Ending, table.Realm.Ending), (ash.Ending, birch.Ending));
        // Everything stands still, and nobody has to be put right any more.
        var (put, x) = (ash.Corrections + birch.Corrections, table["birch"].Journey.Body.X);
        var cedar = table.Seat("cedar");
        table.Run(120, Walk);
        Assert.Equal((put, x, x), (ash.Corrections + birch.Corrections, table["birch"].Journey.Body.X, birch.Journey!.Body.X));
        Assert.Equal((GuestState.Inside, table.Realm.Ending), (cedar.State, cedar.Ending));
        if (!isWon) return;
        table.Run(60 * 4);
        Assert.True(ash.Lands!.Blight.IsCleared && birch.Lands!.Blight.IsCleared);
    }
}
