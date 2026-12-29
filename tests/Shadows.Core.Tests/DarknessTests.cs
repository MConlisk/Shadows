using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;
using Xunit.Abstractions;

namespace Shadows.Core.Tests;

public class DarknessTests(ITestOutputHelper output)
{
    private const double Tick = 1 / 60.0;
    private static readonly int Root = Any.NewJourney().Lands.Blight.Root;

    [Fact]
    public void Corruption_spreads_from_the_bottom_of_every_dial_and_comes_to_the_town_last()
    {
        var (lands, blight) = Fresh();
        blight.Reach = 0;
        Assert.False(blight.IsOn(DimensionId.Bottom, Root));
        blight.Reach = 0.01;
        Assert.True(blight.IsOn(DimensionId.Bottom, Root));
        Assert.False(blight.IsOn(DimensionId.Bottom, Root + 100));
        // As near as it can be without having the town, it has everything else there is but what is about the town itself.
        blight.Reach = Blight.Most - 0.5;
        Assert.False(blight.HasTown);
        Assert.False(blight.IsOn(Town.Dimension, lands.Town.Middle));
        Gen.Select(Any.Id, Gen.Int[0, Land.Width - 1]).Sample((id, x) => blight.IsOn(id, x) || Math.Abs(Land.Between(lands.Town.Middle, x)) <= 128);
        blight.Reach = 1000;
        Assert.Equal(Blight.Most, blight.Reach);
        Assert.True(blight.HasTown && blight.IsOn(Town.Dimension, lands.Town.Middle));
    }

    /// <summary>So it is only ever one number, and whoever knows it knows everything about where the corruption is.</summary>
    [Fact]
    public void Wherever_corruption_is_it_goes_on_being_as_it_reaches_further() =>
        Gen.Select(Any.Id, Gen.Int[-9999, 9999], Gen.Double[0, Blight.Most], Gen.Double[0, 5]).Sample((id, x, reach, more) =>
        {
            var (_, blight) = Fresh();
            blight.Reach = reach;
            var was = blight.IsOn(id, x);
            // One click nearer to the bottom, it is no less far gone.
            foreach (var dial in Enum.GetValues<Dial>()) if (id.WayTo(DimensionId.Bottom, dial) is not 0 and var way) Assert.True(!was || blight.IsOn(id.Turn(dial, Math.Sign(way)), x));
            blight.Reach = reach + more;
            Assert.True(!was || blight.IsOn(id, x));
        }, iter: 500);

    [Theory]
    [InlineData(Mode.Normal, false)]
    [InlineData(Mode.Hardcore, true)]
    public void A_claim_keeps_corruption_off_in_a_normal_world_and_not_in_a_hardcore_one(Mode mode, bool isTaken)
    {
        var realm = Any.NewRealm(mode: mode);
        Assert.Equal(ClaimOutcome.Granted, realm.Claims.Place("birch", Any.Middle, 500, 300));
        var land = realm.Claims.StrongholdOf("birch")!;
        realm.Lands.Blight.Reach = Blight.Most;
        Assert.Equal(isTaken, realm.Lands.Blight.IsOn(Any.Middle, 500));
        Assert.True(realm.Lands.Blight.IsOn(Any.Middle, land.First - 1));
    }

    [Fact]
    public void Nobody_can_claim_corrupted_land()
    {
        var realm = Any.NewRealm(x: 700);
        realm.Lands.Blight.Reach = Blight.Most;
        var (ash, told) = Enter(realm, "ash");
        Stand(realm, ash, 0.5);
        var beside = new Spot(ash.Journey.Body.Column + 2, 0);
        beside = beside with { Row = ash.Journey.ColumnAt(beside.X).Surface - 1 };
        Assert.Equal(ClaimOutcome.Blighted, ash.Journey.ForeseeClaim(beside)?.Outcome);
        realm.Act(ash, new Intent { Place = beside, Holding = Tile.ClaimStone });
        Assert.Contains(told, n => n.Kind == NoticeKind.Unclaimable);
        Assert.Null(realm.Claims.Of("ash"));
        Assert.Equal(1, ash.Journey.Has(Tile.ClaimStone));
        realm.Lands.Blight.Reach = 0;
        realm.Act(ash, new Intent { Place = beside, Holding = Tile.ClaimStone });
        Assert.NotNull(realm.Claims.Of("ash"));
    }

    [Fact]
    public void It_spreads_while_somebody_is_playing_and_waits_while_nobody_is()
    {
        var realm = Any.NewRealm();
        Assert.Equal(Darkness.AtFirst, realm.Lands.Blight.Reach);
        for (var n = 0; n < 600; n++) realm.Step();
        Assert.Equal(Darkness.AtFirst, realm.Lands.Blight.Reach);
        Enter(realm, "ash");
        for (var n = 0; n < 6000; n++) realm.Step();
        Assert.Equal(Darkness.AtFirst + 100 / Darkness.PerClick, realm.Lands.Blight.Reach, 6);
    }

    [Fact]
    public void Everyone_hears_of_it_coming_nearer_and_of_it_having_the_town_and_losing_it()
    {
        var realm = Any.NewRealm();
        var (_, told) = Enter(realm, "ash");
        foreach (var reach in new[] { 39.999999, 40.5, 103.9999999, 90 })
        {
            realm.Lands.Blight.Reach = reach;
            for (var n = 0; n < 3; n++) realm.Step();
        }
        Assert.Equal([new Notice(NoticeKind.Nearing, A: 64), new Notice(NoticeKind.TownTaken)], told.Where(n => n.Kind != NoticeKind.Blighted));
        realm.Lands.Blight.Reach = Blight.Most;
        realm.Step();
        realm.DarknessKept = realm.DarknessKept with { Resting = 1, Health = 0 };
        for (var n = 0; n < 3; n++) realm.Step();
        Assert.Equal(NoticeKind.TownFreed, told[^1].Kind);
    }

    /// <summary>Somebody who has only just come has to be able to stand somewhere.</summary>
    [Fact]
    public void Once_it_has_the_town_there_is_no_work_to_be_had_but_nobody_comes_to_harm_there()
    {
        var realm = new Realm(random: new Random(3));
        var (ash, _) = Enter(realm, "ash");
        var marrow = realm.Town.Villagers.First(v => v.Trade == Trade.Hunting);
        Send(ash, Town.Dimension, marrow.X);
        realm.Lands.Blight.Reach = Blight.Most;
        Stand(realm, ash, 5);
        Assert.Equal(ash.Journey.Character.FullHealth, ash.Journey.Health);
        realm.Take(ash, Trade.Hunting, 0);
        Assert.Empty(ash.Quests.Taken);
        realm.Lands.Blight.Reach = 50;
        realm.Take(ash, Trade.Hunting, 0);
        Assert.Single(ash.Quests.Taken);
    }

    [Fact]
    public void Corrupted_land_wears_away_whoever_is_on_it_until_they_are_by_a_lamp()
    {
        var realm = Any.NewRealm(x: 700);
        realm.Lands.Blight.Reach = Blight.Most;
        var (ash, told) = Enter(realm, "ash");
        var full = ash.Journey.Health;
        Stand(realm, ash, 10);
        Assert.Equal(full - 10 * Darkness.Wither, ash.Journey.Health, 0.5);
        Assert.Single(told, n => n.Kind == NoticeKind.Blighted);
        var (x, y) = (ash.Journey.Body.Column + 3, ash.Journey.ColumnAt(ash.Journey.Body.Column + 3).Surface - 1);
        realm.Lands.Change(ash.Journey.Here, x, y, Tile.Lamp);
        Stand(realm, ash, 0.5);
        var before = ash.Journey.Health;
        Stand(realm, ash, 8);
        Assert.True(ash.Journey.Health > before);
        realm.Lands.Change(ash.Journey.Here, x, y, Tile.Air);
        Stand(realm, ash, 90);
        Assert.Contains(told, n => n == new Notice(NoticeKind.Fell));
    }

    [Fact]
    public void Its_heart_hangs_over_its_root_until_somebody_comes_and_then_throws_lightning_and_sinks()
    {
        var realm = Any.NewRealm(DimensionId.Bottom, Root + 200);
        var (ash, _) = Enter(realm, "ash");
        Stand(realm, ash, 1, isSafe: true);
        Assert.Equal((Mood.Asleep, Root + 0.5), (realm.Heart!.Mood, realm.Heart.X));
        Send(ash, DimensionId.Bottom, Root + 20);
        var moods = new List<Mood>();
        for (var n = 0; n < 60 * 30; n++)
        {
            Stand(realm, ash, Tick, isSafe: true);
            var heart = realm.Heart!;
            if (moods.LastOrDefault() != heart.Mood) moods.Add(heart.Mood);
            if (heart.Mood is Mood.Gathering or Mood.Striking) Assert.InRange(heart.Marks.Count, 1, Heart.MostMarks);
            else Assert.Empty(heart.Marks);
            Assert.InRange(Math.Abs(Land.Between(Root, heart.X)), 0, 45);
        }
        Assert.Equal([Mood.Stalking, Mood.Gathering, Mood.Striking, Mood.Stalking, Mood.Gathering, Mood.Striking, Mood.Stalking, Mood.Gathering, Mood.Striking, Mood.Spent, Mood.Stalking], moods.Take(11));
        Send(ash, Any.Middle, 0);
        Stand(realm, ash, 20, isSafe: true);
        Assert.Equal(Mood.Asleep, realm.Heart!.Mood);
    }

    [Fact]
    public void Lightning_hurts_whoever_stands_on_its_mark_and_nobody_with_a_roof_over_them_or_out_of_its_way()
    {
        foreach (var (hasRoof, isMoved) in new[] { (false, false), (true, false), (false, true) })
        {
            var realm = Any.NewRealm(DimensionId.Bottom, Root + 12);
            var (ash, _) = Enter(realm, "ash");
            while (realm.Heart?.Mood != Mood.Gathering) Stand(realm, ash, Tick, isSafe: true);
            var at = ash.Journey.Body.Column;
            Assert.Contains(at, realm.Heart.Marks);
            var over = (int)ash.Journey.Body.Feet - 5;
            if (hasRoof) for (var x = at - 25; x <= at + 25; x++) realm.Lands.Change(DimensionId.Bottom, x, Math.Min(over, realm.Lands.At(DimensionId.Bottom, x).Surface - 1), Tile.Stone);
            if (isMoved) Send(ash, DimensionId.Bottom, Enumerable.Range(at - 30, 60).First(x => realm.Heart.Marks.All(m => Math.Abs(m - x) > 3) && Math.Abs(realm.Heart.X - x) > 6));
            var health = ash.Journey.Health;
            while (realm.Heart.Mood == Mood.Gathering) Stand(realm, ash, Tick);
            Assert.Equal(!hasRoof && !isMoved, ash.Journey.Health < health - 10);
        }
    }

    /// <summary>All that everyone is trying to do, in one go.</summary>
    [Fact]
    public void Hurting_the_heart_drives_the_corruption_back_and_beating_it_clears_everywhere_until_it_comes_again()
    {
        var realm = Any.NewRealm(DimensionId.Bottom, Root);
        realm.Lands.Blight.Reach = 60;
        var (ash, told) = Enter(realm, "ash");
        var (birch, heard) = Enter(realm, "birch");
        Any.School(ash.Journey.Character, CharacterClass.Fighter, (AttributeKind.Strength, 15));
        ash.Journey.Pack.Add(new Item(Gear.Sword, Grade.Crystal), 1);
        Send(birch, Town.Dimension, realm.Town.Middle);
        Stand(realm, ash, Tick, isSafe: true);
        var (least, wasHurt, ticks) = (realm.Lands.Blight.Reach, false, 0);
        for (; ticks < 60 * 600 && realm.Heart is not null; ticks++)
        {
            Stand(realm, ash, Tick, isSafe: true, strikeAt: realm.Heart);
            if (realm.Heart is not { } heart) break;
            Assert.True(realm.Lands.Blight.Reach <= least + Tick);
            least = realm.Lands.Blight.Reach;
            wasHurt |= heart.Health is > 0.1f and < 0.9f;
            Assert.Equal(60 - (1 - heart.Health) * Darkness.DrivenBack, least, 0.6);
        }
        Assert.True(wasHurt);
        Assert.Null(realm.Heart);
        // One person with the best there is, whom nothing can hurt. It is no quick thing even so.
        output.WriteLine($"beaten in {ticks / 60} seconds");
        Assert.InRange(ticks / 60, 60, 400);
        Assert.Contains(new Notice(NoticeKind.HeartBeaten, "ash"), told);
        Assert.Contains(new Notice(NoticeKind.HeartBeaten, "ash"), heard);
        Assert.True(ash.Journey.Pack[Tile.Crystal] >= 20);
        Assert.Equal(0, birch.Journey.Pack[Tile.Crystal]);

        for (var n = 0; n < 60 * 30; n++) realm.Step();
        Assert.Equal(0, realm.Lands.Blight.Reach);
        realm.DarknessKept = realm.DarknessKept with { Resting = 0.05 };
        for (var n = 0; n < 10; n++) realm.Step();
        Assert.Equal(NoticeKind.HeartBack, told[^1].Kind);
        Assert.Equal((1f, 1), (realm.Heart!.Health, realm.DarknessKept.Beaten));
        Assert.Equal(Darkness.AtFirst, realm.Lands.Blight.Reach, 0.01);
    }

    [Fact]
    public void It_mends_once_it_is_left_alone_but_the_corruption_has_its_ground_to_win_again()
    {
        var realm = Any.NewRealm();
        Enter(realm, "ash");
        realm.DarknessKept = new DarknessState(50, 0.5, 0, 0);
        for (var n = 0; n < 60 * 150; n++) realm.Step();
        Assert.Equal(1, realm.Heart!.Health);
        Assert.InRange(realm.Lands.Blight.Reach, 50, 50.2);
    }

    [Fact]
    public void The_darkness_is_kept_in_a_save_and_a_damaged_one_is_refused()
    {
        foreach (var kept in new[] { new DarknessState(41.25, 0.375, 2, 0), new DarknessState(3, 0, 1, 900) })
        {
            var realm = Any.NewRealm();
            realm.DarknessKept = kept;
            Assert.Equal(kept, Through(realm).DarknessKept);
            Assert.Equal(kept.Resting > 0, Through(realm).Heart is null && kept.Health == 0);
        }
        var bad = Any.NewRealm();
        bad.DarknessKept = new DarknessState(41.25, double.NaN, 0, 0);
        Assert.Throws<InvalidDataException>(() => Through(bad));

        static Realm Through(Realm realm)
        {
            using var stream = new MemoryStream();
            SavedRealm.Write(stream, realm);
            stream.Position = 0;
            return SavedRealm.Read(stream);
        }
    }

    private static (Lands Lands, Blight Blight) Fresh() => Any.NewJourney().Lands is var lands ? (lands, lands.Blight) : default;

    private static (Traveller Who, List<Notice> Told) Enter(Realm realm, string name)
    {
        var (who, told) = (Any.Enter(realm, name), new List<Notice>());
        realm.Told += (t, notice) => { if (t == who) told.Add(notice); };
        return (who, told);
    }

    private static void Send(Traveller who, DimensionId id, int x)
    {
        who.Journey.Curtain.Jump(id, x);
        who.Journey.Body.State = new BodyState(x + 0.5, who.Journey.ColumnAt(x).Surface, 0, 0, false, 1);
    }

    /// <param name="isSafe">Nothing that hurts them matters.</param>
    private static void Stand(Realm realm, Traveller who, double seconds, bool isSafe = false, Heart? strikeAt = null)
    {
        for (var n = 0; n < Math.Max(1, Math.Round(seconds / Tick)); n++)
        {
            var body = who.Journey.Body;
            var way = strikeAt is null ? 0 : Land.Between(body.X, strikeAt.X);
            realm.Act(who, new Intent
            {
                Walk = Math.Abs(way) > 3 ? Math.Sign(way) : 0, Run = true, Jump = strikeAt is not null && Math.Abs(way) > 3 && Math.Abs(body.SpeedX) < 0.5,
                Strike = strikeAt is null ? null : new Spot((int)Math.Floor(body.X + way), (int)Math.Floor(strikeAt.Row)), Holding = strikeAt is null ? default : new Item(Gear.Sword, Grade.Crystal),
            });
            realm.Step();
            if (isSafe) who.Journey.Correct(who.Journey.Character.FullHealth, 0);
        }
    }
}
