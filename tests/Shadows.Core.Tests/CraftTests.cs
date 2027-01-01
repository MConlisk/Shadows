using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

public class CraftTests
{
    [Fact]
    public void Benches_learn_the_grades_in_the_order_the_game_is_played()
    {
        Assert.Equal([Grade.Wood, Grade.Stone, Grade.EnhancedStone], Learnt(Station.WorkBench));
        Assert.Equal([Grade.Copper, Grade.EnhancedCopper, Grade.Iron, Grade.EnhancedIron], Learnt(Station.AdvancedBench).Take(4));
        Assert.Equal(Grade.EnhancedUmbrite, Learnt(Station.AdvancedBench)[^1]);
        // Between them, tools and weapons come in every grade there is, and so does armor.
        Assert.Equal(Learnt(Station.WorkBench).Concat(Learnt(Station.AdvancedBench)), Learnt(Station.WeaponBench));
        Assert.Equal(Enum.GetValues<Grade>().Where(g => g >= Grade.Hide), Learnt(Station.ArmorBench));

        static Grade[] Learnt(Station station) => [.. Enumerable.Range(1, Craft.TopLevel(station)).SelectMany(level => Craft.GradesAt(station, level))];
    }

    [Fact]
    public void A_better_grade_is_better_at_everything()
    {
        foreach (var grades in new[] { Craft.At(Station.WeaponBench), [.. Craft.At(Station.WorkBench), .. Craft.At(Station.AdvancedBench)], Craft.At(Station.ArmorBench) })
        {
            var makings = grades.Where(r => r.Makes.AsGear is not null).Select(r => r.Makes.AsGear!.Value.Grade).Distinct().Order().Select(g => g.Making()).ToArray();
            Assert.All(makings.Zip(makings.Skip(1)), pair => Assert.True(pair.First.Speed <= pair.Second.Speed && pair.First.Harm + pair.First.Armor < pair.Second.Harm + pair.Second.Armor));
        }
    }

    [Fact]
    public void Every_bench_and_item_survives_being_a_number()
    {
        foreach (var station in Enum.GetValues<Station>().Where(s => s != Station.Hands))
            for (var level = 1; level <= Craft.TopLevel(station); level++) Assert.Equal((station, level), Craft.Bench(station, level).Bench());
        Item[] all = [.. Enum.GetValues<Tile>(), .. Enum.GetValues<Good>(), Item.Cutter,
            .. Enum.GetValues<Part>().Where(p => p.IsThing()).Select(p => (Item)p), .. from gear in Enum.GetValues<Gear>() where gear != Gear.Cutter from grade in Enum.GetValues<Grade>() select new Item(gear, grade)];
        Assert.Equal(all.Length, all.Distinct().Count());
        foreach (var item in all)
        {
            Assert.True(Item.TryRead(item.Code, out var back));
            Assert.Equal(item, back);
        }
        // And as many cards as anybody could seal, and as many insurance cards as there can be.
        Assert.Equal(all.Length + Item.MostSealed + Item.MostPolicies, Enumerable.Range(0, ushort.MaxValue + 1).Count(code => Item.TryRead((ushort)code, out _)));
    }

    /// <summary>
    /// Plays the whole ladder from bare hands: whatever can be dug, hunted or made is had, until there is nothing new. Alone, a
    /// player of any class gets to the bottom of the mine and has everything but the best of the other classes' crafts.
    /// </summary>
    [Fact]
    public void Everything_there_is_can_be_reached_from_bare_hands()
    {
        var made = Character.Classes.SelectMany(who =>
        {
            var had = ReachedAlone(who);
            Assert.All(Craft.All, r => Assert.True(had[r.Makes] > 0 == (r.Master == CharacterClass.None || r.Master == who), $"{r.Makes.Code} for a {who}"));
            return had.Counts.Keys;
        }).ToHashSet();
        Assert.All(Craft.All, r => Assert.Contains(r.Makes, made));
        // Each class has something nobody else can make.
        Assert.All(Character.Classes, who => Assert.Contains(Craft.All, r => r.Master == who));
    }

    private static Pack ReachedAlone(CharacterClass who)
    {
        var (pack, levels, you) = (new Pack(), new Dictionary<Station, int> { [Station.Hands] = 1 }, new Character());
        Any.School(you, who, (AttributeKind.Skill, Grade.EnhancedUmbrite.Asks()));
        foreach (var good in Enum.GetValues<BeastKind>().SelectMany(k => Bestiary.Of(k).Leaves).Select(l => l.What).Append(Good.Fiber).Distinct()) pack.Add(good, 1000);
        for (var before = -1; before != pack.Counts.Count + levels.Values.Sum();)
        {
            before = pack.Counts.Count + levels.Values.Sum();
            foreach (var tile in new[] { Tile.Dirt, Tile.Sand, Tile.Stone, Tile.Deepstone, Tile.Trunk }.Concat(Enum.GetValues<Tile>().Where(t => t.IsOre())))
                if (Tools.CanBreak(tile, true, pack, you) && pack[tile.Yield()] == 0) pack.Add(tile.Yield(), 1000);
            foreach (var recipe in Craft.All)
                if (recipe.Level <= levels.GetValueOrDefault(recipe.At) && you.CanMake(recipe) && pack[recipe.Makes] == 0 && pack.Holds(recipe.Needs)) pack.Add(recipe.Makes, 1000);
            foreach (var station in Enum.GetValues<Station>().Where(s => s != Station.Hands))
                if (levels.GetValueOrDefault(station) is var level && (level == 0 ? pack[Craft.Bench(station, 1)] > 0 : level < Craft.TopLevel(station) && pack.Holds(Craft.Upgrade(station, level + 1)))) levels[station] = level + 1;
        }
        Assert.All(Enum.GetValues<Station>(), s => Assert.Equal(Craft.TopLevel(s), levels[s]));
        return pack;
    }

    [Fact]
    public void Nothing_needs_more_than_anyone_can_carry_and_nothing_made_is_heavier_than_what_went_into_it()
    {
        var weakest = new Character().Carries;
        Assert.All(Craft.All, r => Assert.InRange(Weight(r.Needs), r.Count * r.Makes.Weight, weakest));
        foreach (var station in Enum.GetValues<Station>())
            for (var level = 2; level <= Craft.TopLevel(station); level++) Assert.InRange(Weight(Craft.Upgrade(station, level)), 1, weakest);

        static int Weight(IEnumerable<(Item Item, int Count)> all) => all.Sum(a => a.Item.Weight * a.Count);
    }

    [Fact]
    public void Making_takes_exactly_what_it_says_and_nothing_can_be_made_without_the_bench_or_the_makings() =>
        Gen.Select(Gen.Int[-2, Craft.All.Length + 2].Array[1, 25], Gen.Int[1, 10], Gen.Int[0, 30], Gen.Enum<CharacterClass>(), Gen.Int[0, 12]).Sample((asks, level, each, who, points) =>
        {
            var realm = Any.NewRealm();
            var t = Any.Enter(realm, "ash");
            if (who != CharacterClass.None) Any.School(t.Journey.Character, who, (AttributeKind.Skill, Math.Min(Character.MostOfOne, t.Journey.Character[AttributeKind.Skill] + points)));
            var skill = t.Journey.Character[AttributeKind.Skill];
            var (pack, spot) = (t.Journey.Pack, new Spot(2, t.Journey.ColumnAt(2).Surface - 1));
            foreach (var station in new[] { Station.WorkBench, Station.AdvancedBench, Station.WeaponBench })
                realm.Lands.Change(Any.Middle, spot.X + (int)station, spot.Row, Craft.Bench(station, Math.Min(level, Craft.TopLevel(station))));
            foreach (var item in new Item[] { Tile.Wood, Tile.Stone, Tile.Coal, Tile.Copper, Tile.Iron, Good.Hide }) if (each > 0) pack.Add(item, each);
            foreach (var which in asks)
            {
                var before = pack.Counts.ToDictionary();
                realm.Make(t, which);
                if (which < 0 || which >= Craft.All.Length)
                {
                    Assert.Equal(before, pack.Counts);
                    continue;
                }
                var recipe = Craft.All[which];
                var may = recipe.At is Station.Hands or Station.WorkBench or Station.AdvancedBench or Station.WeaponBench
                    && (recipe.At == Station.Hands || recipe.Level <= Math.Min(level, Craft.TopLevel(recipe.At))) && recipe.Needs.All(n => before.GetValueOrDefault(n.Item) >= n.Count)
                    && recipe.Skill <= skill && (recipe.Master == CharacterClass.None || recipe.Master == who);
                if (may)
                {
                    foreach (var (item, count) in recipe.Needs) if ((before[item] -= count) == 0) before.Remove(item);
                    before[recipe.Makes] = before.GetValueOrDefault(recipe.Makes) + recipe.Count;
                }
                Assert.Equal(before, pack.Counts);
            }
        }, iter: 150);

    [Fact]
    public void A_bench_is_bettered_where_it_stands_and_keeps_its_level_when_it_is_moved()
    {
        var realm = Any.NewRealm();
        var t = Any.Enter(realm, "ash");
        var told = new List<Notice>();
        realm.Told += (_, notice) => told.Add(notice);
        t.Journey.Pack.Add(Tile.Wood, 12);
        realm.Make(t, Craft.All.IndexOf(Craft.At(Station.Hands)[0]));
        Assert.Equal([new KeyValuePair<Item, int>(Tile.WorkBench1, 1)], t.Journey.Pack.Counts);

        Settle(realm, t);
        var spot = Enumerable.Range(2, 3).Select(x => new Spot(x, t.Journey.ColumnAt(x).Surface - 1)).First(s => t.Journey.CanPlace(s, Tile.WorkBench1));
        Assert.False(t.Journey.CanPlace(spot with { Row = spot.Row - 1 }, Tile.WorkBench1));
        realm.Act(t, new Intent { Place = spot, Holding = Tile.WorkBench1 });
        Assert.Equal((spot, 1), t.Journey.BenchNear(Station.WorkBench));
        realm.Upgrade(t, Station.WorkBench);
        Assert.Equal(1, t.Journey.BenchNear(Station.WorkBench)!.Value.Level);
        foreach (var (item, count) in Craft.Upgrade(Station.WorkBench, 2)) t.Journey.Pack.Add(item, count);
        realm.Upgrade(t, Station.WorkBench);
        realm.Upgrade(t, Station.AdvancedBench);
        Assert.Equal((spot, 2), t.Journey.BenchNear(Station.WorkBench));
        Assert.Empty(t.Journey.Pack.Counts);
        Assert.Equal(new Notice(NoticeKind.Upgraded, A: (int)Station.WorkBench, B: 2), told[^1]);

        for (var n = 0; n < 120; n++) realm.Act(t, new Intent { Dig = spot });
        Assert.Null(t.Journey.BenchNear(Station.WorkBench));
        Assert.Equal(1, t.Journey.Pack[Tile.WorkBench2]);
    }

    [Fact]
    public void A_bench_on_someone_elses_land_can_be_worked_at_but_not_changed()
    {
        var realm = Any.NewRealm();
        var t = Any.Enter(realm, "ash");
        realm.Lands.Change(Any.Middle, 3, t.Journey.ColumnAt(3).Surface - 1, Tile.WorkBench1);
        realm.Claims.Place("birch", Any.Middle, 5, 200);
        t.Journey.Pack.Add(Tile.Wood, 100);
        t.Journey.Pack.Add(Tile.Stone, 100);
        realm.Upgrade(t, Station.WorkBench);
        Assert.Equal(1, t.Journey.BenchNear(Station.WorkBench)!.Value.Level);
        realm.Make(t, Enumerable.Range(0, Craft.All.Length).First(n => Craft.All[n].Makes == new Item(Gear.Pick, Grade.Wood)));
        Assert.Equal(Grade.Wood, t.Journey.Pack.Best(Gear.Pick));
    }

    [Fact]
    public void Hard_rock_wants_a_good_enough_pick_but_whatever_people_build_comes_down_by_hand()
    {
        var (journey, _, _, lands) = Any.NewJourney();
        for (var n = 0; n < 60; n++) journey.Step(new Intent(), Journey.Tick);
        var spot = new Spot(journey.Body.Column + 2, (int)journey.Body.Feet - 1);
        foreach (var (tile, least) in new[] { (Tile.Coal, Grade.Wood), (Tile.Copper, Grade.Stone), (Tile.Iron, Grade.Copper), (Tile.Crystal, Grade.Gold), (Tile.Umbrite, Grade.Crystal) })
        {
            var (pack, able) = (new Pack(), Able());
            Assert.False(Tools.CanBreak(tile, true, pack, able));
            if (least > Grade.Wood) pack.Add(new Item(Gear.Pick, least - 1));
            Assert.False(Tools.CanBreak(tile, true, pack, able));
            pack.Add(new Item(Gear.Pick, least));
            Assert.True(Tools.CanBreak(tile, true, pack, able));
            // Having one is nothing without being able to use it.
            Assert.Equal(least < Grade.Copper, Tools.CanBreak(tile, true, pack, new Character()));
        }
        foreach (var tile in Enum.GetValues<Tile>().Where(t => t.IsPlaceable() && t != Tile.ClaimStone))
        {
            lands.Change(Any.Middle, spot.X, spot.Row, tile);
            Assert.True(journey.CanDig(spot), $"{tile} would wall someone in");
            Assert.Null(journey.Lacks(spot));
            Assert.InRange(journey.DigTime(spot), 0.1, 10);
        }
    }

    [Fact]
    public void Tools_make_digging_faster_and_the_best_one_is_always_used()
    {
        var (pack, able) = (new Pack(), Able());
        var last = Tools.Toil(Tile.Stone, pack, able);
        foreach (var grade in new[] { Grade.Wood, Grade.Stone, Grade.EnhancedStone, Grade.Copper, Grade.Iron, Grade.EnhancedCrystal, Grade.EnhancedUmbrite })
        {
            pack.Add(new Item(Gear.Pick, grade));
            Assert.True(Tools.Toil(Tile.Stone, pack, able) < last);
            last = Tools.Toil(Tile.Stone, pack, able);
        }
        pack.Add(new Item(Gear.Pick, Grade.Stone));
        Assert.Equal(last, Tools.Toil(Tile.Stone, pack, able));
        Assert.True(Tools.Toil(Tile.Stone, pack, new Character()) > last);
        Assert.Equal(2, Tools.Toil(Tile.Wood, pack, able)); // A pick is no axe.
    }

    [Fact]
    public void Better_weapons_hit_harder_and_better_armor_softens_the_blow()
    {
        var fists = Harm(default, null);
        var (wood, iron) = (Harm(new Item(Gear.Sword, Grade.Wood), null), Harm(new Item(Gear.Sword, Grade.Iron), null));
        Assert.True(fists < wood && wood < iron);
        Assert.True(Harm(new Item(Gear.Sword, Grade.Iron), Grade.Copper) < iron);
        // Equals take about ten blows to settle it, whatever they are made of.
        foreach (var grade in Enum.GetValues<Grade>().Where(g => g.Making() is { Harm: > 0, Armor: > 0 })) Assert.InRange(100 / Harm(new Item(Gear.Sword, grade), grade), 8, 12);
        // Holding out a sword you don't have is only a fist.
        Assert.Equal(fists, Harm(new Item(Gear.Sword, Grade.Gold), null, has: false));

        static double Harm(Item with, Grade? against, bool has = true)
        {
            var realm = Any.NewRealm();
            var (ash, birch) = (Any.Enter(realm, "ash"), Any.Enter(realm, "birch"));
            Any.School(ash.Journey.Character, CharacterClass.Fighter, (AttributeKind.Strength, Grade.EnhancedUmbrite.Asks()));
            Any.School(birch.Journey.Character, CharacterClass.Warden, (AttributeKind.Toughness, Grade.EnhancedUmbrite.Asks()), (AttributeKind.Agility, Grade.EnhancedUmbrite.Asks()));
            if (has && !with.IsNothing) ash.Journey.Pack.Add(with);
            if (against is { } grade) foreach (var piece in new[] { Gear.Helm, Gear.Mail, Gear.Boots }) birch.Journey.Pack.Add(new Item(piece, grade));
            Settle(realm, ash, birch);
            birch.Journey.Body.State = birch.Journey.Body.State with { X = ash.Journey.Body.X + 1.5 };
            var before = birch.Journey.Health;
            realm.Act(ash, new Intent { Holding = with, Strike = new Spot(birch.Journey.Body.Column, (int)birch.Journey.Body.Waist) });
            return before - birch.Journey.Health;
        }
    }

    [Fact]
    public void A_beast_leaves_something_for_everyone_who_helped()
    {
        var realm = Any.NewRealm();
        var (ash, birch, cedar) = (Any.Enter(realm, "ash"), Any.Enter(realm, "birch"), Any.Enter(realm, "cedar"));
        Any.School(ash.Journey.Character, CharacterClass.Fighter, (AttributeKind.Strength, 13));
        ash.Journey.Pack.Add(new Item(Gear.Sword, Grade.EnhancedCrystal));
        Settle(realm, ash, birch, cedar);
        var beast = realm.Loose(BeastKind.Tusker, Any.Middle, ash.Journey.Body.X + 2, ash.Journey.Body.Feet);
        // Birch only has fists, but drawing blood is enough.
        for (var n = 0; n < 60 && beast.Health > 0; n++) foreach (var t in new[] { birch, ash }) realm.Act(t, new Intent { Holding = new Item(Gear.Sword, Grade.EnhancedCrystal), Strike = new Spot(beast.Body.Column, (int)beast.Body.Waist) });
        Assert.True(beast.Health <= 0);
        foreach (var (good, count) in Bestiary.Of(BeastKind.Tusker).Leaves)
            Assert.Equal((count, count, 0), (ash.Journey.Pack[good], birch.Journey.Pack[good], cedar.Journey.Pack[good]));
        Assert.Equal((beast.Experience, 0), (birch.Journey.Character.Experience, cedar.Journey.Character.Experience));
    }

    [Fact]
    public void Beasts_leave_paper_money_and_materials_and_crafting_uses_meat_hide_and_bone()
    {
        foreach (var beast in Enum.GetValues<BeastKind>().Where(k => !k.IsBandit()))
        {
            var leaves = Bestiary.Of(beast).Leaves;
            Assert.Contains(leaves, l => l.What == Good.Money && l.Count > 0);
            Assert.Equal(leaves.Count, leaves.Select(l => l.What).Distinct().Count());
            Assert.All(leaves, l => Assert.True(l.Count > 0 && Item.TryRead(((Item)l.What).Code, out _)));
        }
        foreach (var good in new[] { Good.Meat, Good.Hide, Good.Bone }) Assert.Contains(Craft.All, r => r.Needs.Any(n => n.Item == good));
        Assert.Contains(Craft.All, r => r.Makes == Tile.Lamp && r.Needs.Any(n => n.Item == Good.Meat));
        Assert.Contains(Craft.All, r => r.Makes == Part.Button && r.Needs.Any(n => n.Item == Good.Bone));
    }

    /// <summary>Someone who can use any tool there is.</summary>
    private static Character Able()
    {
        var able = new Character();
        Any.School(able, CharacterClass.Smith, (AttributeKind.Skill, Grade.EnhancedUmbrite.Asks()));
        return able;
    }

    private static void Settle(Realm realm, params Traveller[] all)
    {
        for (var n = 0; n < 60; n++) foreach (var t in all) realm.Act(t, new Intent());
    }
}
