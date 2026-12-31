using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Shadows.Game;
using Xunit.Abstractions;

namespace Shadows.Core.Tests;

/// <summary>Rabbits, mice, birds and butterflies: where they are, how they take it, and what becomes of them.</summary>
public class CritterTests(ITestOutputHelper output)
{
    private static readonly BeastKind[] Small = [BeastKind.Rabbit, BeastKind.Mouse, BeastKind.Bird, BeastKind.Butterfly];

    /// <summary>Enough of the darkness that wherever nobody lives has lost some of itself, and not so much that anybody would drop dead.</summary>
    private const double Gone = 60;

    private static void Run(Realm realm, Traveller who, double seconds, Action? each = null)
    {
        for (var n = 0; n < seconds * 60; n++)
        {
            realm.Act(who, new Intent());
            realm.Step();
            each?.Invoke();
        }
    }

    /// <summary>Somewhere dry, and flat enough, where the corruption does harm by then.</summary>
    private static readonly Lazy<int> Bad = new(() =>
    {
        var realm = Any.NewRealm();
        realm.Lands.Blight.Reach = Gone;
        return Enumerable.Range(0, Land.Width).First(x => Enumerable.Range(x - 8, 17).All(c => realm.Lands.Blight.HarmAt(Any.Middle, c) > 0 && realm.Lands.At(Any.Middle, c) is var column && column[column.Surface - 1] == Tile.Air && Math.Abs(column.Surface - realm.Lands.At(Any.Middle, x).Surface) <= 4));
    });

    /// <summary>Whatever isn't one of the small ones is dead as soon as it comes, so that only they can make any difference.</summary>
    private static void Quiet(Realm realm)
    {
        foreach (var beast in realm.Beasts.Where(b => !b.Kind.IsSmall()).ToArray()) realm.Wound(beast, 1e6, "nobody");
    }

    public static TheoryData<string> Everywhere() => [Any.Middle.ToString(), Town.Dimension.ToString(), .. Enumerable.Range(0, 5).Select(n => new DimensionId(((ulong)Noise.Hash(77, n, 1) << 20 ^ Noise.Hash(77, n, 2)) % DimensionId.Count).ToString())];

    [Theory, MemberData(nameof(Everywhere))]
    public void There_are_some_of_each_of_them_wherever_anybody_goes(string code)
    {
        var id = DimensionId.Parse(code);
        var realm = Any.NewRealm(id, id == Town.Dimension ? Any.Land.Town.Middle : 900);
        var ash = Any.Enter(realm, "ash");
        var (seen, most) = (new HashSet<BeastKind>(), 0);
        Run(realm, ash, 75, () =>
        {
            Quiet(realm);
            var near = realm.Beasts.Where(b => b.Kind.IsSmall() && b.Dimension == id && Math.Abs(Land.Between(b.Body.X, ash.Journey.Body.X)) < Curtain.Reach).ToArray();
            seen.UnionWith(near.Select(b => b.Kind));
            most = Math.Max(most, near.Length);
        });
        output.WriteLine($"{string.Join(", ", seen)}, {most} at a time");
        Assert.Subset(seen, new HashSet<BeastKind> { BeastKind.Bird, BeastKind.Butterfly });
        // With water as far as anybody can see there is nowhere for the others to be.
        if (Enumerable.Range(840, 120).Count(x => realm.Lands.At(id, x) is var c && c[c.Surface - 1] == Tile.Water) < 30) Assert.Subset(seen, Small.ToHashSet());
        // No more than six come, but one that had gone a little too far to be counted may be back.
        Assert.InRange(most, 2, 8);
        Assert.Equal(ash.Journey.Character.FullHealth, ash.Journey.Health);
    }

    [Fact]
    public void Under_the_ground_there_are_mice_and_birds_and_butterflies()
    {
        var realm = Any.NewRealm();
        var ash = Any.Enter(realm, "ash");
        var floor = realm.Lands.At(Any.Middle, 0).Surface + 60;
        for (var x = -70; x <= 70; x++) for (var row = floor - 7; row <= floor; row++) realm.Lands.Change(Any.Middle, x, row, row < floor ? Tile.Air : Tile.Stone);
        ash.Journey.Body.State = new BodyState(0.5, floor, 0, 0, true, 1);
        var seen = new HashSet<BeastKind>();
        Run(realm, ash, 75, () =>
        {
            Quiet(realm);
            seen.UnionWith(realm.Beasts.Where(b => b.Kind.IsSmall() && Math.Abs(b.Body.Feet - floor) < 9 && Math.Abs(Land.Between(b.Body.X, 0)) < 50).Select(b => b.Kind));
        });
        Assert.Equal([BeastKind.Mouse, BeastKind.Bird, BeastKind.Butterfly], seen.Order());
    }

    [Fact]
    public void They_leave_everybody_be_until_somebody_hurts_one_and_then_it_goes_for_them_and_nobody_else()
    {
        foreach (var kind in Small)
        {
            var room = new Room();
            var birch = room.Enter("birch", 8);
            var one = room.Realm.Loose(kind, Any.Middle, room.West + 9.5, room.Floor + 1);
            Assert.True(one.IsGentle);
            Stay(20);
            Assert.Equal((room.Journey.Character.FullHealth, birch.Journey.Character.FullHealth), (room.Journey.Health, birch.Journey.Health));

            room.Realm.Wound(one, 0.5, "ash");
            Assert.False(one.IsGentle);
            Stay(20);
            Assert.True(room.Journey.Health < room.Journey.Character.FullHealth, $"a {kind} didn't mind");
            Assert.Equal(birch.Journey.Character.FullHealth, birch.Journey.Health);

            void Stay(double seconds) => Run(room.Realm, room.Ash, seconds, () => room.Realm.Act(birch, new Intent()));
        }
    }

    [Fact]
    public void Once_the_corruption_has_got_into_one_it_goes_for_anybody_and_is_much_harder_to_bring_down()
    {
        foreach (var kind in Small)
        {
            var realm = Any.NewRealm(x: Bad.Value);
            var sound = realm.Loose(kind, Any.Middle, 20, 300);
            realm.Lands.Blight.Reach = Gone;
            var ash = Any.Enter(realm, "ash");
            // Beside a lamp, so that the land itself does them no harm.
            var (x, surface) = (ash.Journey.Body.Column, (int)ash.Journey.Body.Feet);
            realm.Lands.Change(Any.Middle, x, surface - 1, Tile.Lamp);
            var one = realm.Loose(kind, Any.Middle, x + 6.5, realm.Lands.At(Any.Middle, x + 6).Surface);
            Assert.True(one.IsCorrupted && !one.IsGentle && !sound.IsCorrupted);
            Assert.True(one.FullHealth >= 3.9 * sound.FullHealth && one.Harm > 2 * sound.Harm && one.Body.Build.Run > sound.Body.Build.Run);
            Assert.Contains("corrupted", Words.Of(new Notice(NoticeKind.Fell, "", (int)kind + 1 + Notice.Corrupted), "ash"));
            realm.Wound(sound, 1e6, "nobody");
            var worst = ash.Journey.Health;
            Run(realm, ash, 6, () =>
            {
                foreach (var other in realm.Beasts.Where(b => b != one).ToArray()) realm.Wound(other, 1e6, "nobody");
                worst = Math.Min(worst, ash.Journey.Health);
            });
            Assert.True(worst < ash.Journey.Character.FullHealth - 2, $"a corrupted {kind} did nothing");
        }
    }

    [Fact]
    public void Where_the_corruption_does_harm_there_are_no_others_and_never_many_and_none_start_on_claimed_land()
    {
        var x = Bad.Value;
        var realm = Any.NewRealm(x: x);
        realm.Lands.Blight.Reach = Gone;
        var ash = Any.Enter(realm, "ash");
        // All that is to the east of them, as far as anything might come from.
        Assert.Equal(ClaimOutcome.Granted, realm.Claims.Place("birch", Any.Middle, x + Curtain.Reach + 10, 300));
        var came = new HashSet<int>();
        Run(realm, ash, 60, () =>
        {
            foreach (var beast in realm.Beasts.Where(b => b.Kind.IsSmall() && b.Dimension == Any.Middle && came.Add(b.Id)))
            {
                Assert.Equal(realm.Lands.Blight.HarmAt(Any.Middle, beast.Body.Column) > 0, beast.IsCorrupted);
                if (beast.IsCorrupted) Assert.Null(realm.Claims.At(beast.Dimension, beast.Body.Column));
            }
            Assert.InRange(realm.Beasts.Count(b => b.Kind.IsSmall() && b.IsCorrupted), 0, 3);
            Quiet(realm);
            ash.Journey.Correct(ash.Journey.Character.FullHealth, 0);
        });
        Assert.InRange(realm.Beasts.Count(b => b.Kind.IsSmall() && b.IsCorrupted), 1, 3);
    }

    [Fact]
    public void Something_that_looks_for_beasts_takes_no_notice_of_them_unless_they_mean_harm()
    {
        var room = new Room();
        room.Fit(Part.BeastDetector, 10, 1);
        room.Stand(room.Ash, 27);
        var mouse = room.Realm.Loose(BeastKind.Mouse, Any.Middle, room.West + 10.5, room.Floor + 1);
        Assert.False(IsOn());
        room.Realm.Wound(mouse, 0.5, "ash");
        Assert.True(IsOn());

        bool IsOn()
        {
            mouse.Body.State = new BodyState(room.West + 10.5, room.Floor + 1, 0, 0, true, 1);
            room.Realm.Step(1 / 60.0);
            return room.Lands.At(Any.Middle, room.At(10, 1).X).FittingAt(room.At(10, 1).Row).IsOn;
        }
    }
}
