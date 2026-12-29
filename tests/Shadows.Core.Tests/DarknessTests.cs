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

    private static readonly Dial[] AllDials = Enum.GetValues<Dial>();

    /// <summary>The rule it all follows from: a dial of its own for each of ours, that covers more and more of it from the bottom up.</summary>
    [Fact]
    public void Each_click_takes_one_piece_from_every_dimension_with_that_dial_where_the_corruption_has_got_to() =>
        Gen.Select(Any.Id, Any.Dial, Gen.Int[0, Blight.Most - 1], Gen.Int[0, Land.Width - 1]).Sample((id, dial, reach, x) =>
        {
            var (_, blight) = Fresh();
            blight.Reach = reach;
            var (turned, taking) = (Turned(blight, dial), blight.Taking!.Value);
            Assert.Equal(8 - id.Nearness(dial, 8) * 8 <= turned, blight.Has(id, dial, x));
            var before = blight.PiecesAt(id, x);
            blight.Reach = reach + 1;
            // It takes no other piece, and that one only if it was the very next.
            Assert.Equal(0, (blight.PiecesAt(id, x) ^ before) & ~(1 << (int)taking));
            Assert.Equal(turned + (dial == taking ? 1 : 0), Turned(blight, dial));
        }, iter: 600);

    [Fact]
    public void No_dial_of_it_is_ever_more_than_a_click_ahead_and_the_town_loses_its_pieces_last()
    {
        var (lands, blight) = Fresh();
        for (var reach = 0; reach < Blight.Most; reach++)
        {
            blight.Reach = reach;
            var turned = AllDials.Select(d => Turned(blight, d)).ToArray();
            Assert.Equal(reach, turned.Sum());
            Assert.InRange(turned.Max() - turned.Min(), 0, 1);
            Assert.Equal(Math.Max(0, reach - 84), blight.OfTown);
            Assert.Equal(blight.OfTown, System.Numerics.BitOperations.PopCount((uint)blight.PiecesAt(Town.Dimension, lands.Town.Middle)));
            Assert.Equal(12, System.Numerics.BitOperations.PopCount((uint)blight.PiecesAt(DimensionId.Bottom, reach * 40)));
        }
        Assert.False(blight.HasTown);
        blight.Reach = 1000;
        Assert.True(blight is { Reach: Blight.Most, HasTown: true, OfTown: 12, Taking: null });
        blight.Reach = -1000;
        Assert.True(blight is { Reach: Blight.Cleared, IsCleared: true, Taking: null } && blight.PiecesAt(DimensionId.Bottom, 0) == 0);
    }

    [Fact]
    public void A_piece_goes_black_from_one_place_both_ways_round_the_world()
    {
        var (_, blight) = Fresh();
        blight.Reach = 30.25;
        var dial = blight.Taking!.Value;
        var next = DimensionId.Bottom.Turn(dial, Turned(blight, dial) + 1);
        for (var x = 0; x < Land.Width; x++) Assert.Equal(Math.Abs(Land.Between(Root, x)) < Land.Width / 8, blight.Has(next, dial, x));
        blight.Reach = 30.999;
        Assert.False(blight.Has(next, dial, Root + Land.Width / 2));
        blight.Reach = 31;
        Assert.True(blight.Has(next, dial, Root + Land.Width / 2));
        Assert.False(blight.Has(next.Turn(dial, 1), dial, Root));
    }

    [Fact]
    public void What_goes_first_is_different_in_every_world_and_always_the_same_in_one()
    {
        static Dial?[] Order(ulong seed)
        {
            var blight = new Lands(new Land(seed), new EditBook(), new ClaimBook()).Blight;
            return [.. Enumerable.Range(0, Blight.Most).Select(n => { blight.Reach = n; return blight.Taking; })];
        }
        Assert.Equal(Order(4), Order(4));
        Assert.NotEqual(Order(4), Order(5));
    }

    /// <summary>So it is only ever one number, and whoever knows it knows everything about where the corruption is.</summary>
    [Fact]
    public void Wherever_corruption_is_it_goes_on_being_as_it_reaches_further() =>
        Gen.Select(Any.Id, Gen.Int[-9999, 9999], Gen.Double[0, Blight.Most], Gen.Double[0, 5]).Sample((id, x, reach, more) =>
        {
            var (_, blight) = Fresh();
            blight.Reach = reach;
            var (was, harm) = (blight.PiecesAt(id, x), blight.HarmAt(id, x));
            blight.Reach = reach + more;
            Assert.Equal(was, was & blight.PiecesAt(id, x));
            Assert.True(blight.HarmAt(id, x) >= harm);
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
        Assert.Equal(isTaken ? 0xFFF : 0, realm.Lands.Blight.PiecesAt(Any.Middle, 500));
        Assert.Equal(0xFFF, realm.Lands.Blight.PiecesAt(Any.Middle, land.First - 1));
    }

    [Fact]
    public void Nobody_can_claim_land_with_little_left_of_it()
    {
        var realm = Any.NewRealm(x: 700);
        realm.Lands.Blight.Reach = NearlyAll;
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
        for (var n = 0; n < 600; n++) realm.Step();
        Assert.Equal((0, 0), (realm.Lands.Blight.Reach, realm.Played));
        Enter(realm, "ash");
        for (var n = 0; n < 6000; n++) realm.Step();
        Assert.Equal(100 / Darkness.PerClick, realm.Lands.Blight.Reach, 6);
        Assert.Equal(100, realm.Played, 6);
    }

    [Fact]
    public void Everyone_hears_of_it_as_it_spreads_and_of_each_piece_the_town_loses()
    {
        var realm = Any.NewRealm(Any.Middle.Across, 100);
        var (ash, told) = Enter(realm, "ash");
        foreach (var reach in new[] { 23.9999999, 47.9999999, 71.9999999, 84.9999999, 94.9999999 })
        {
            realm.Lands.Blight.Reach = reach;
            for (var n = 0; n < 3; n++) realm.Step();
            ash.Journey.Correct(100, 0);
        }
        Assert.Equal([1, 2, 3], told.Where(n => n.Kind == NoticeKind.Spreading).Select(n => n.A));
        Assert.Equal([11, 1], told.Where(n => n.Kind == NoticeKind.TownLosing).Select(n => n.B));
    }

    [Fact]
    public void Whoever_is_there_when_a_piece_goes_is_told_which_and_nobody_is_told_twice()
    {
        var realm = Any.NewRealm();
        var blight = realm.Lands.Blight;
        blight.Reach = 40;
        var dial = blight.Taking!.Value;
        var next = DimensionId.Top.Turn(dial, 8 - Turned(blight, dial) - 1);
        var (ash, told) = Enter(realm, "ash");
        // Not at the very place it starts from, where it is as soon as it has begun.
        Send(ash, next, Root + 40);
        realm.Step();
        Assert.DoesNotContain(told, n => n.Kind == NoticeKind.Blackened);
        for (var n = 0; n < 5; n++)
        {
            blight.Reach = n % 2 == 0 ? 40.5 : 40;
            realm.Step();
        }
        Assert.Equal(new Notice(NoticeKind.Blackened, A: (int)dial), Assert.Single(told, n => n.Kind == NoticeKind.Blackened));
    }

    /// <summary>Somebody who has only just come has to be able to stand somewhere, right up to the end.</summary>
    [Fact]
    public void Nobody_comes_to_harm_in_the_town_however_little_is_left_of_it()
    {
        var realm = new Realm(random: new Random(3));
        var (ash, _) = Enter(realm, "ash");
        realm.Lands.Blight.Reach = 95.9;
        Stand(realm, ash, 5);
        Assert.Equal(ash.Journey.Character.FullHealth, ash.Journey.Health);
    }

    [Fact]
    public void The_less_is_left_of_a_place_the_faster_it_wears_somebody_away_until_they_are_by_a_lamp()
    {
        var realm = Any.NewRealm(x: 700);
        realm.Lands.Blight.Reach = NearlyAll;
        var (ash, told) = Enter(realm, "ash");
        var (full, here) = (ash.Journey.Health, ash.Journey.Here);
        var harm = realm.Lands.Blight.HarmAt(here, 700);
        Assert.InRange(harm, 0.5, 1);
        Stand(realm, ash, 10, isAlone: true);
        Assert.Equal(full - 10 * Darkness.Wither * harm, ash.Journey.Health, 0.5);
        Assert.Single(told, n => n.Kind == NoticeKind.Blighted);
        var (x, y) = (ash.Journey.Body.Column + 3, ash.Journey.ColumnAt(ash.Journey.Body.Column + 3).Surface - 1);
        realm.Lands.Change(here, x, y, Tile.Lamp);
        Stand(realm, ash, 0.5, isAlone: true);
        var before = ash.Journey.Health;
        Stand(realm, ash, 8, isAlone: true);
        Assert.True(ash.Journey.Health > before);
        realm.Lands.Change(here, x, y, Tile.Air);
        Stand(realm, ash, 90, isAlone: true);
        Assert.Contains(told, n => n == new Notice(NoticeKind.Fell));
        // Two pieces gone is only sad.
        Gen.Select(Any.Id, Gen.Double[0, Blight.Most]).Sample((id, reach) =>
        {
            var (_, blight) = Fresh();
            blight.Reach = reach;
            var pieces = System.Numerics.BitOperations.PopCount((uint)blight.PiecesAt(id, 9));
            Assert.Equal(pieces <= 2, blight.HarmAt(id, 9) <= 0);
            Assert.Equal(pieces >= 6, blight.IsLost(id, 9));
        }, iter: 300);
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
    public void Hurting_the_heart_drives_the_corruption_back_and_stopping_it_ends_the_world_for_everybody()
    {
        var realm = Any.NewRealm(DimensionId.Bottom, Root);
        realm.Lands.Blight.Reach = 60;
        var (ash, _) = Enter(realm, "ash");
        var birch = Any.Enter(realm, "birch");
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
        // One person with the best there is, whom nothing can hurt. It is no quick thing even so.
        output.WriteLine($"stopped in {ticks / 60} seconds");
        Assert.InRange(ticks / 60, 60, 400);
        Assert.Equal((Outcome.Won, "ash"), (realm.Ending.How, realm.Ending.Who));
        Assert.Equal(realm.Played, realm.Ending.Played);

        // It draws back out of everywhere, and nothing else ever happens there again.
        var played = realm.Played;
        for (var n = 0; n < 60 * 8; n++) realm.Step();
        Assert.True(realm.Lands.Blight.IsCleared);
        IsOver(realm, birch, played);
    }

    [Fact]
    public void Once_the_town_has_lost_every_piece_of_itself_the_world_is_lost_for_everybody()
    {
        var realm = new Realm(random: new Random(3));
        var (ash, _) = Enter(realm, "ash");
        realm.Loose(BeastKind.Tusker, Town.Dimension, realm.Town.West - 20, 200);
        realm.Lands.Blight.Reach = Blight.Most - 0.5 / Darkness.PerClick;
        for (var n = 0; n < 60 && !realm.Ending.IsOver; n++) realm.Step();
        Assert.Equal((Outcome.Lost, ""), (realm.Ending.How, realm.Ending.Who));
        Assert.True(realm.Lands.Blight.HasTown);
        IsOver(realm, ash, realm.Played);
    }

    private static void IsOver(Realm realm, Traveller who, double played)
    {
        Assert.Empty(realm.Beasts);
        var (x, health, ending) = (who.Journey.Body.X, who.Journey.Health, realm.Ending);
        for (var n = 0; n < 120; n++)
        {
            realm.Act(who, new Intent { Walk = 1 });
            realm.Step();
        }
        Assert.Equal((x, played, ending), (who.Journey.Body.X, realm.Played, realm.Ending));
        Assert.True(who.Journey.Health >= health);
        using var stream = new MemoryStream();
        SavedRealm.Write(stream, realm);
        stream.Position = 0;
        Assert.Equal(ending, SavedRealm.Read(stream).Ending);
    }

    [Fact]
    public void It_mends_once_it_is_left_alone_but_the_corruption_has_its_ground_to_win_again()
    {
        var realm = Any.NewRealm();
        Enter(realm, "ash");
        realm.DarknessKept = new DarknessState(50, 0.5);
        for (var n = 0; n < 60 * 150; n++) realm.Step();
        Assert.Equal(1, realm.Heart!.Health);
        Assert.InRange(realm.Lands.Blight.Reach, 50, 50.2);
    }

    [Fact]
    public void The_darkness_is_kept_in_a_save_and_a_damaged_one_is_refused()
    {
        foreach (var kept in new[] { new DarknessState(41.25, 0.375), new DarknessState(-1, 0) })
        {
            var realm = Any.NewRealm();
            realm.DarknessKept = kept;
            Assert.Equal(kept, Through(realm).DarknessKept);
            Assert.Equal(kept.Health == 0, Through(realm).Heart is null && Through(realm).DarknessKept.Health == 0);
        }
        var bad = Any.NewRealm();
        bad.DarknessKept = new DarknessState(41.25, double.NaN);
        Assert.Throws<InvalidDataException>(() => Through(bad));

        static Realm Through(Realm realm)
        {
            using var stream = new MemoryStream();
            SavedRealm.Write(stream, realm);
            stream.Position = 0;
            return SavedRealm.Read(stream);
        }
    }

    /// <summary>As near as it can be to having everything while the town still stands.</summary>
    private const double NearlyAll = 84;

    /// <summary>How many clicks one of its dials has turned, told from what it covers.</summary>
    private static int Turned(Blight blight, Dial dial) => Enumerable.Range(0, 9).Last(n => n == 0 || blight.GoneBy(DimensionId.Bottom.Turn(dial, n % 16), dial, 0) == double.PositiveInfinity);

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
    /// <param name="isAlone">Whatever comes near is dead at once.</param>
    private static void Stand(Realm realm, Traveller who, double seconds, bool isSafe = false, Heart? strikeAt = null, bool isAlone = false)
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
            if (isAlone) foreach (var beast in realm.Beasts.ToArray()) realm.Wound(beast, 1e6, "nobody");
            if (isSafe) who.Journey.Correct(who.Journey.Character.FullHealth, 0);
        }
    }
}
