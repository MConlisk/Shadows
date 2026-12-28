using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Net.Tests;

public class MachineTests
{
    private const int West = -8, Wide = 24, High = 18;

    /// <summary>A room in the rock with a platform in it that a button at the bottom or the top calls, and a cart along its floor.</summary>
    private static int Furnish(Realm realm)
    {
        var (lands, id) = (realm.Lands, Table.Middle);
        var floor = lands.At(id, 0).Surface + 50;
        for (var x = West - 2; x < West + Wide + 2; x++)
            for (var row = floor - High - 2; row <= floor + 2; row++)
                lands.Change(id, x, row, x >= West && x < West + Wide && row <= floor && row > floor - High ? Tile.Air : Tile.Brick);
        for (var up = 0; up <= 12; up++) Fit(0, up, Part.WallTrack, up is 0 or 12);
        foreach (var up in new[] { 0, 12 })
        {
            Fit(1, up, Part.None, true);
            Fit(2, up, Part.Button, true);
        }
        for (var x = 5; x < 13; x++) Fit(x, 0, Part.GroundTrack, x is 6 or 11);
        Fit(6, 1, Part.Button, true);
        Fit(11, 1, Part.Button, true);
        for (var n = 0; n < 2; n++) lands.Join(id, new Joint(n == 0 ? null : lands.Machines.All.Single(), MachineKind.Platform, new Spot(0, floor), false, (-n, 0)), Tile.Platform);
        for (var n = 0; n < 3; n++) lands.Join(id, new Joint(n == 0 ? null : lands.Machines.All.Last(), MachineKind.Cart, new Spot(6, floor), false, (n - 1, 0)), Tile.Cart);
        // A wheel that the button under it sets going.
        for (var up = 3; up <= 13; up++) Fit(9, up, up == 13 ? Part.WallSpinner : up == 3 ? Part.Button : Part.None, true);
        for (var n = 0; n < 3; n++) lands.Join(id, new Joint(n == 0 ? null : lands.Machines.All.Last(), MachineKind.Wheel, new Spot(9, floor - 13), false, (n, 0)), Tile.Wood);
        return floor;

        void Fit(int x, int up, Part part, bool wire) => lands.Fit(id, x, floor - up, default(Fitting).With(part).Wire(wire));
    }

    private static void Stand(Traveller who, double x, double feet)
    {
        who.Journey.Curtain.Jump(Table.Middle, (int)Math.Floor(x));
        who.Journey.Body.State = new BodyState(x, feet, 0, 0, true, 1);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(8, 0)]
    [InlineData(6, 5)]
    public void Over_a_slow_connection_a_rider_and_whoever_watches_both_see_them_on_what_they_ride(int delay, int jitter)
    {
        var random = new Random(delay);
        int Delay() => delay + random.Next(jitter + 1);
        using var table = new Table();
        var floor = Furnish(table.Realm);
        var (ash, birch) = (table.Seat("ash", Delay), table.Seat("birch", Delay));
        table.Run(60);
        Stand(table["ash"], 0.5, floor);
        Stand(table["birch"], 10, floor);
        table.Run(60);
        Assert.Equal(floor, ash.Journey!.Body.Feet);
        var corrected = ash.Corrections;
        ash.Work(new Spot(2, floor));
        var (highest, rode) = ((double)floor, 0);
        for (var n = 0; n < 260; n++)
        {
            table.Run(1);
            var lift = ash.Lands!.Machines.In(Table.Middle).Single(m => m.Kind == MachineKind.Platform);
            // On their own screen they never leave the floor of it, whatever word is still on its way.
            Assert.Equal(lift.PlaceOf((0, 0), ash.Lands.LayoutOf(Table.Middle)).Row, ash.Journey.Body.Feet, 0.01);
            highest = Math.Min(highest, ash.Journey.Body.Feet);
            var seen = birch.Others.Single(o => o.Name == "ash");
            if (seen.Rides == 0) continue;
            rode++;
            var theirs = birch.Lands!.Machines[seen.Rides]!;
            Assert.Equal(theirs.PlaceOf((0, 0), birch.Lands.LayoutOf(Table.Middle)).Row, seen.Feet, 0.01);
        }
        Assert.Equal((floor - 12.0, table["ash"].Journey.Body.State), (highest, ash.Journey.Body.State));
        Assert.True(rode > 60);
        // Nobody can foresee being pressed for, but from there on they know what is coming.
        if (jitter == 0) Assert.InRange(ash.Corrections - corrected, 0, 3);
        AssertAlike(table, floor, ash, birch);
    }

    [Fact]
    public void Someone_who_comes_later_sees_what_moves_as_it_is_and_what_is_wired()
    {
        using var table = new Table();
        var floor = Furnish(table.Realm);
        var ash = table.SeatOwner("ash");
        table.Run(5);
        Stand(table["ash"], 10, floor);
        table.Run(2);
        ash.Work(new Spot(11, floor - 1));
        table.Run(20);
        // It is on its way as they arrive.
        Assert.Contains(table.Realm.Lands.Machines.All, m => !m.IsSettled);
        var birch = table.Seat("birch", () => 4);
        table.Run(200);
        AssertAlike(table, floor, ash, birch);
        table.Realm.Lands.Detach(table.Realm.Lands.Machines.All.First(), (0, 0));
        table.Run(10);
        Assert.DoesNotContain(birch.Lands!.Machines.All, m => m.Kind == MachineKind.Platform);
        Assert.Equal(2, birch.Lands.Machines.All.Count);
        AssertAlike(table, floor, ash, birch);
    }

    [Fact]
    public void Whatever_buttons_are_pressed_everyone_ends_up_with_the_same_world() =>
        Gen.Select(Gen.Int[0, 6], Gen.Int[1, 50], Gen.Bool).Array[1, 14].Sample(acts =>
        {
            using var table = new Table();
            var floor = Furnish(table.Realm);
            var (ash, birch) = (table.SeatOwner("ash"), table.Seat("birch", () => 5));
            table.Run(30);
            Stand(table["ash"], 0.5, floor - 1);
            Stand(table["birch"], 7, floor - 1);
            foreach (var (act, ticks, isAsh) in acts)
            {
                var guest = isAsh ? ash : birch;
                if (act < 5) guest.Work(new[] { new Spot(2, floor), new Spot(2, floor - 12), new Spot(6, floor - 1), new Spot(11, floor - 1), new Spot(9, floor - 3) }[act]);
                table.Run(ticks, (g, _) => g == guest && act >= 5 ? new Intent { Walk = act == 5 ? 1 : -1, Jump = ticks % 3 == 0 } : new Intent());
            }
            table.Run(300);
            AssertAlike(table, floor, ash, birch);
        }, iter: 40);

    private static void AssertAlike(Table table, int floor, params ReadOnlySpan<Guest> guests)
    {
        var lands = table.Realm.Lands;
        foreach (var guest in guests)
        {
            Assert.Equal(lands.Machines.All.Select(Still).Order(), guest.Lands!.Machines.All.Select(Still).Order());
            // What goes on turning is as far round for everyone, but for the little that a guest is ahead.
            foreach (var (one, other) in lands.Machines.All.Zip(guest.Lands.Machines.All)) if (one.Spins) Assert.InRange((other.Motion.Progress - one.Motion.Progress + 1) % 1, 0, 0.06);
            for (var x = West; x < West + Wide; x++)
            {
                var (here, there) = (lands.At(Table.Middle, x), guest.Lands.At(Table.Middle, x));
                for (var row = floor - High; row <= floor + 1; row++) Assert.Equal((x, row, here[row], here.FittingAt(row)), (x, row, there[row], there.FittingAt(row)));
            }
            Assert.Equal(table[guest.Named].Journey.Body.State, guest.Journey!.Body.State);
        }

        static (int, MachineKind, Motion) Still(Machine m) => (m.Number, m.Kind, m is { Spins: true, IsSettled: false } ? m.Motion with { Progress = 0 } : m.Motion);
    }

    [Fact]
    public void Everyone_sees_a_wheel_go_round_together_and_stop_together()
    {
        using var table = new Table();
        var floor = Furnish(table.Realm);
        var (ash, birch) = (table.SeatOwner("ash"), table.Seat("birch", () => 6));
        table.Run(30);
        Stand(table["ash"], 9.5, floor);
        table.Run(2);
        ash.Work(new Spot(9, floor - 3));
        table.Run(60 * 12);
        var wheel = table.Realm.Lands.Machines.All.Single(m => m.Spins);
        Assert.Equal((false, true), (wheel.IsSettled, wheel.Motion.IsTurned));
        AssertAlike(table, floor, ash, birch);
        // Someone who comes only now sees it going too.
        var cedar = table.Seat("cedar", () => 3);
        table.Run(60);
        AssertAlike(table, floor, ash, birch, cedar);
        ash.Work(new Spot(9, floor - 3));
        // It has come to rest when the host says so, and never on anyone's own guess.
        for (var n = 0; n < 60 * 6; n++)
        {
            table.Run(1);
            foreach (var guest in new[] { ash, birch, cedar }) Assert.True(wheel.IsSettled || !guest.Lands!.Machines[wheel.Number]!.IsSettled);
        }
        Assert.Equal((true, Tile.Wood), (wheel.IsSettled, birch.Lands!.At(Table.Middle, 11)[floor - 13]));
        AssertAlike(table, floor, ash, birch, cedar);
    }
}
