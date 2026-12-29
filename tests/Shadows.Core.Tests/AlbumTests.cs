using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

public class AlbumTests
{
    private const double Tick = 1 / 60.0;

    [Fact]
    public void Everyone_starts_with_a_snapshot_of_the_town_and_can_never_lose_it()
    {
        var realm = Any.NewRealm();
        var ash = Any.Enter(realm, "ash");
        var first = Assert.Single(ash.Journey.Album.All);
        Assert.True(realm.Lands.Town.Covers(first.Dimension, first.X));
        realm.Discard(ash, 0);
        Assert.Same(first, Assert.Single(ash.Journey.Album.All));
    }

    [Fact]
    public void Stepping_into_the_one_of_the_town_takes_you_to_the_town_from_anywhere() =>
        Any.Id.Sample(id =>
        {
            var realm = Any.NewRealm(id, 1900);
            var ash = Any.Enter(realm, "ash");
            realm.LookInto(ash, 0);
            Wait(realm, ash, Journey.LookingIn + 0.1);
            Assert.True(realm.Lands.Town.Covers(ash.Journey.Here, ash.Journey.Body.Column));
            Assert.True(ash.Journey.Curtain.IsWhole);
            Assert.Null(ash.Journey.Looking);
        }, iter: 20);

    [Fact]
    public void A_snapshot_takes_you_straight_back_to_where_you_took_it()
    {
        var realm = Any.NewRealm(x: 700);
        var ash = Any.Enter(realm, "ash");
        Wait(realm, ash, 1);
        var (x, feet) = (ash.Journey.Body.X, ash.Journey.Body.Feet);
        realm.Capture(ash);
        realm.LookInto(ash, 0);
        Wait(realm, ash, Journey.LookingIn + 0.1);
        Assert.Equal(Town.Dimension, ash.Journey.Here);
        realm.LookInto(ash, 1);
        Wait(realm, ash, Journey.LookingIn - 0.5);
        Assert.Equal(Town.Dimension, ash.Journey.Here);
        Wait(realm, ash, 1);
        Assert.Equal(Any.Middle, ash.Journey.Here);
        Assert.InRange(ash.Journey.Body.X, x - 1, x + 1);
        Assert.InRange(ash.Journey.Body.Feet, feet - 1.1, feet + 0.1);
    }

    [Fact]
    public void Anything_but_standing_still_breaks_it_off()
    {
        var realm = Any.NewRealm();
        var ash = Any.Enter(realm, "ash");
        var told = new List<NoticeKind>();
        realm.Told += (_, notice) => told.Add(notice.Kind);
        var spot = new Spot(2, 300);
        foreach (var want in new Intent[] { new() { Walk = 1 }, new() { Jump = true }, new() { Down = true }, new() { Dig = spot }, new() { Place = spot }, new() { Strike = spot } })
        {
            told.Clear();
            realm.LookInto(ash, 0);
            Wait(realm, ash, 1);
            Assert.NotNull(ash.Journey.Looking);
            realm.Act(ash, want);
            Assert.Null(ash.Journey.Looking);
            Assert.Contains(NoticeKind.LookedAway, told);
        }
        // And so does a blow.
        Wait(realm, ash, 3);
        realm.LookInto(ash, 0);
        Wait(realm, ash, 1);
        Assert.True(ash.Journey.Hurt(5, 1, "birch", null));
        Wait(realm, ash, Journey.LookingIn);
        Assert.Equal(Any.Middle, ash.Journey.Here);
    }

    /// <summary>A snapshot is a way to a place, and not a way past the walls that have been put round it since.</summary>
    [Fact]
    public void A_snapshot_of_what_is_someone_elses_land_now_leaves_you_outside_it()
    {
        var realm = Any.NewRealm(x: 500);
        var (ash, birch) = (Any.Enter(realm, "ash"), Any.Enter(realm, "birch"));
        var told = new List<Notice>();
        realm.Told += (who, notice) => { if (who == ash) told.Add(notice); };
        Wait(realm, ash, 0.5);
        realm.Capture(ash);
        realm.Capture(birch);
        Assert.Equal(ClaimOutcome.Granted, realm.Claims.Place("birch", Any.Middle, 505, 300));
        foreach (var who in new[] { ash, birch }) Go(realm, who, 0);
        foreach (var who in new[] { ash, birch }) Go(realm, who, 1);
        var land = realm.Claims.StrongholdOf("birch")!;
        Assert.Equal(Any.Middle, ash.Journey.Here);
        Assert.NotSame(land, realm.Claims.At(Any.Middle, ash.Journey.Body.Column));
        Assert.InRange(ash.Journey.Body.X, 500 - 2 * ClaimBook.FirstReach, 500);
        Assert.Equal("birch", Assert.Single(told, n => n.Kind == NoticeKind.Barred).Who);
        // It is no obstacle to whoever's land it is.
        Assert.Same(land, realm.Claims.At(Any.Middle, birch.Journey.Body.Column));

        static void Go(Realm realm, Traveller who, int which)
        {
            realm.LookInto(who, which);
            Wait(realm, who, Journey.LookingIn + 0.1);
        }
    }

    [Fact]
    public void An_album_is_full_at_twelve_and_has_room_again_when_one_is_thrown_away()
    {
        var realm = Any.NewRealm();
        var ash = Any.Enter(realm, "ash");
        var told = new List<Notice>();
        realm.Told += (_, notice) => told.Add(notice);
        for (var n = 0; n < Album.Most; n++) realm.Capture(ash);
        Assert.Equal(Album.Most, ash.Journey.Album.All.Count);
        Assert.Equal([.. Enumerable.Range(2, Album.Most - 1).Select(n => (NoticeKind.Captured, n)), (NoticeKind.AlbumFull, 0)], told.Select(n => (n.Kind, n.A)));
        realm.Discard(ash, 5);
        realm.Discard(ash, 99);
        Assert.Equal(Album.Most - 1, ash.Journey.Album.All.Count);
        realm.LookInto(ash, Album.Most - 1);
        Assert.Null(ash.Journey.Looking);
    }

    [Fact]
    public void An_album_is_kept_through_a_death_and_through_a_save()
    {
        var realm = Any.NewRealm(mode: Mode.Hardcore);
        var ash = Any.Enter(realm, "ash");
        Wait(realm, ash, 0.5);
        realm.Capture(ash);
        var taken = Assert.Single(ash.Journey.Album.Taken);
        for (var n = 0; n < 20 && ash.Journey.Fallen <= 0; n++)
        {
            ash.Journey.Hurt(60, 1, "birch", null);
            Wait(realm, ash, 1);
        }
        Assert.True(ash.Journey.Fallen > 0);
        realm.Capture(ash);
        Wait(realm, ash, 5);
        Assert.Equal([taken], ash.Journey.Album.Taken);

        using var stream = new MemoryStream();
        SavedRealm.Write(stream, realm);
        stream.Position = 0;
        var again = Any.Enter(SavedRealm.Read(stream), "ash");
        Assert.Equal([taken], again.Journey.Album.Taken);
    }

    private static void Wait(Realm realm, Traveller who, double seconds)
    {
        for (var n = 0; n < seconds / Tick; n++) realm.Act(who, new Intent());
    }
}
