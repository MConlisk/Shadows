using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

public class TownTests
{
    private static readonly Town Town = Any.Land.Town;

    [Fact]
    public void Everyone_new_starts_in_the_square_and_can_walk_to_every_villager()
    {
        var realm = new Realm();
        var t = Any.Enter(realm, "ash");
        Assert.Equal(Town.Dimension, t.Journey.Here);
        foreach (var villager in Town.Villagers.OrderBy(v => Math.Abs(v.X - Town.Middle)))
        {
            for (var n = 0; n < 60 * 20 && Math.Abs(villager.X + 0.5 - t.Journey.Body.X) > 1.5; n++) realm.Act(t, new Intent { Walk = Math.Sign(villager.X - t.Journey.Body.X) });
            Assert.Equal(villager, Town.Beside(t.Journey.Here, t.Journey.Body.X, t.Journey.Body.Feet));
        }
    }

    [Fact]
    public void You_can_walk_out_of_either_gate_and_back()
    {
        foreach (var way in new[] { -1, 1 })
        {
            var realm = new Realm();
            var t = Any.Enter(realm, "ash");
            var goal = Town.Middle + way * (Town.Wide / 2 + 20);
            for (var n = 0; n < 60 * 30 && Math.Sign(goal - t.Journey.Body.X) == way; n++) realm.Act(t, new Intent { Walk = way, Run = true, Jump = t.Journey.Body.SpeedX == 0 && n % 30 < 14 });
            Assert.False(Town.Covers(t.Journey.Here, t.Journey.Body.Column), $"{way}: stopped at {t.Journey.Body.X - Town.Middle:0}");
            for (var n = 0; n < 60 * 30 && Math.Abs(t.Journey.Body.X - Town.Middle) > 3; n++) realm.Act(t, new Intent { Walk = -way, Run = true, Jump = t.Journey.Body.SpeedX == 0 && n % 30 < 14 });
            Assert.True(Town.Covers(t.Journey.Here, t.Journey.Body.Column));
        }
    }

    [Fact]
    public void Nobody_can_dig_build_or_claim_in_it()
    {
        var realm = new Realm();
        var t = Any.Enter(realm, "ash");
        t.Journey.Pack.Add(Tile.Stone, 5);
        for (var n = 0; n < 30; n++) realm.Act(t, new Intent());
        for (var x = -5; x <= 5; x++)
            for (var row = -5; row <= 3; row++)
            {
                var spot = new Spot(Town.Middle + x, Town.Level + row);
                Assert.False(t.Journey.CanDig(spot));
                Assert.False(t.Journey.CanPlace(spot, Tile.Stone));
                realm.Act(t, new Intent { Place = spot, Holding = Tile.ClaimStone });
                Assert.Equal(ClaimOutcome.TooClose, t.Journey.Claimed);
            }
        Assert.Empty(realm.Claims.All);
    }

    [Fact]
    public void What_was_there_before_the_town_gives_way_to_it()
    {
        var claims = new ClaimBook();
        Assert.Equal(ClaimOutcome.Granted, claims.Place("ash", Town.Dimension, Town.Middle + 30, 300));
        Assert.Equal(ClaimOutcome.Granted, claims.Place("birch", Town.Dimension, Town.Middle + 1000, 300));
        var edits = new EditBook();
        edits.Record(Town.Dimension, Town.Middle, Town.Level, Tile.Air);
        Assert.Equal(Tile.Stone, new Lands(Any.Land, edits, claims).At(Town.Dimension, Town.Middle)[Town.Level]);
        Assert.Null(claims.Of("ash"));
        Assert.NotNull(claims.Of("birch"));
    }

    [Fact]
    public void Its_echoes_fade_like_any_other_building()
    {
        var lands = new Lands(Any.Land, new EditBook(), new ClaimBook());
        int Wood(int clicks) => Enumerable.Range(Town.West, Town.Wide).Sum(x => Enumerable.Range(Town.Level - 30, 34).Count(r => lands.At(Town.Dimension.Turn(Dial.Grass, clicks), x)[r] == Tile.Wood));
        Assert.True(Wood(0) > 100);
        Assert.Equal(Wood(0), Wood(1));
        Assert.InRange(Wood(2), 1, Wood(1) - 1);
        Assert.Equal(0, Wood(3));
        var far = Town.Dimension.Turn(Dial.Grass, 5);
        Assert.All(Enumerable.Range(Town.West - 30, Town.Wide + 60), x => Assert.True(lands.At(far, x).Raw.SequenceEqual(Any.Land.Raise(Any.Land.Survey(far), x).Raw)));
    }

    /// <summary>Everything that lives anywhere at least so far from the town, in some kind of country that somewhere like that has.</summary>
    private static readonly Dictionary<int, HashSet<BeastKind>> LivingBeyond = new[] { 0, 60 }.ToDictionary(far => far, far => Enumerable.Range(0, 400)
        .Select(n => new DimensionId(((ulong)Noise.Hash(5, n, 1) << 20 ^ Noise.Hash(5, n, 2)) % DimensionId.Count)).Where(id => id.ClicksTo(Town.Dimension) >= far)
        // The dead are in ruins, and those are everywhere but right by the town.
        .SelectMany(id => Any.Land.Survey(id).Climate.Has.SelectMany(b => Bestiary.LivingIn(id, b, 0)).Concat(Bestiary.LivingIn(id, Biome.Meadow, 200))).Concat(far > 0 ? [BeastKind.Skeleton, BeastKind.Ghast] : []).ToHashSet());

    [Fact]
    public void Offers_are_a_choice_that_stays_put_and_can_really_be_done() =>
        Gen.Select(Gen.ULong, Gen.String[Gen.Char.AlphaNumeric, 1, 12], Gen.Int[0, 60]).Sample((world, name, finished) =>
        {
            var log = new QuestLog();
            Assert.True(log.Restore(finished, []));
            foreach (var trade in new[] { Trade.Hunting, Trade.Gathering })
            {
                var offers = log.Offers(world, name, trade);
                Assert.Equal(QuestLog.OffersEach, offers.Select(o => (o.Beast, o.Tile)).Distinct().Count());
                Assert.Equal(offers, log.Offers(world, name, trade));
                foreach (var offer in offers)
                {
                    Assert.Equal(trade, offer.From);
                    Assert.True(new QuestLog().Restore(0, [(offer, 0)]));
                    // Nobody is asked for more than the weakest could bring.
                    Assert.True(offer.Beast is not null || offer.Count * ((Item)offer.Tile).Weight <= new Character().Carries);
                    // Whatever they ask to have hunted lives somewhere at least that far off.
                    if (offer.Beast is { } beast) Assert.Contains(beast, LivingBeyond[offer.Far == 0 ? 0 : 60]);
                    Assert.InRange(offer.Far, 0, 60);
                }
            }
        }, iter: 300);

    [Fact]
    public void Gathering_what_was_asked_and_handing_it_in_makes_your_land_wider()
    {
        var realm = new Realm();
        var t = Any.Enter(realm, "ash");
        var told = new List<Notice>();
        realm.Told += (_, notice) => told.Add(notice);
        realm.Take(t, Trade.Gathering, 0);
        Assert.Empty(t.Quests.Taken); // Not from across the square.
        WalkTo(realm, t, Trade.Gathering);
        realm.Take(t, Trade.Gathering, 0);
        realm.Take(t, Trade.Gathering, 0); // The same one twice is still one.
        var (quest, _) = Assert.Single(t.Quests.Taken);

        t.Journey.Pack.Add(quest.Tile, quest.Count - 1);
        realm.Talk(t, Trade.Gathering);
        Assert.Single(t.Quests.Taken);
        t.Journey.Pack.Add(quest.Tile, 3);
        realm.Talk(t, Trade.Gathering);
        Assert.Empty(t.Quests.Taken);
        Assert.Equal(2, t.Journey.Pack[quest.Tile]);
        Assert.Equal(quest.Lamps, t.Journey.Pack[Tile.Lamp]);
        Assert.Equal(ClaimBook.FirstReach + quest.Land, realm.Claims.ReachOf("ash"));
        Assert.Contains(told, n => n.Kind == NoticeKind.QuestDone && n.A == quest.Land);
        Assert.Equal(1, t.Quests.Finished);
        Assert.Equal(quest.Experience, t.Journey.Character.Experience);
    }

    [Fact]
    public void Hunting_counts_for_everyone_who_drew_blood_and_only_far_enough_out()
    {
        var realm = Any.NewRealm();
        var (ash, birch) = (Any.Enter(realm, "ash"), Any.Enter(realm, "birch"));
        var clicks = Any.Middle.ClicksTo(Town.Dimension);
        ash.Quests.Restore(0, [(new Quest(BeastKind.Tusker, Tile.Air, 2, clicks, 5, 2), 0), (new Quest(BeastKind.Tusker, Tile.Air, 2, clicks + 1, 5, 2), 0)]);
        birch.Quests.Restore(0, [(new Quest(BeastKind.Tusker, Tile.Air, 2, 0, 5, 2), 0)]);
        for (var n = 0; n < 60; n++) foreach (var t in realm.Here) realm.Act(t, new Intent());
        var beast = realm.Loose(BeastKind.Tusker, Any.Middle, ash.Journey.Body.X + 2.5, ash.Journey.Body.Feet);
        for (var n = 0; n < 60 * 30 && beast.Health > 0; n++)
        {
            foreach (var t in realm.Here) realm.Act(t, new Intent { Strike = new Spot(beast.Body.Column, (int)beast.Body.Waist), Walk = Math.Sign(beast.Body.X - t.Journey.Body.X) * 0.5f });
            realm.Step();
        }
        Assert.True(beast.Health <= 0);
        Assert.Equal([1, 0], ash.Quests.Taken.Select(q => q.Slain));
        Assert.Equal(1, birch.Quests.Taken[0].Slain);
    }

    private static void WalkTo(Realm realm, Traveller t, Trade trade)
    {
        var x = Town.Villagers.First(v => v.Trade == trade).X;
        for (var n = 0; n < 60 * 20 && Math.Abs(x + 0.5 - t.Journey.Body.X) > 1.5; n++) realm.Act(t, new Intent { Walk = Math.Sign(x - t.Journey.Body.X) });
    }
}
