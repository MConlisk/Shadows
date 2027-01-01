using Shadows.Core.Dimensions;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

public class CharacterTests
{
    [Fact]
    public void What_someone_is_can_only_be_earned_and_is_chosen_once() =>
        Gen.Select(Gen.Int[0, 9], Gen.Int[0, 4], Gen.Int[0, 900]).Array[1, 80].Sample(deeds =>
        {
            var you = new Character();
            foreach (var (deed, which, much) in deeds)
            {
                var before = you.State;
                var (unspent, level) = (you.Unspent, you.Level);
                switch (deed)
                {
                    case 0:
                        Assert.Equal(before.Class == CharacterClass.None && which > 0, you.TryChoose((CharacterClass)which));
                        break;
                    case < 3:
                        Assert.Equal(you.Learn(much), you.Level > level);
                        Assert.Equal(unspent + Character.PointsEach * (you.Level - level), you.Unspent);
                        break;
                    default:
                        var could = you.CanRaise((AttributeKind)which);
                        Assert.Equal(could, you.TryRaise((AttributeKind)which));
                        Assert.Equal(unspent - (could ? 1 : 0), you.Unspent);
                        break;
                }
                Assert.InRange(you.Unspent, 0, Character.PointsEach * (Character.TopLevel - 1));
                Assert.All(Character.Attributes, kind => Assert.InRange(you[kind], Character.AtFirst, Character.MostOfOne));
                Assert.True(before.Class == CharacterClass.None || before.Class == you.Class);
                var again = new Character();
                Assert.True(again.TryRestore(you.State));
                Assert.Equal((you.State, you.Level, you.Unspent), (again.State, again.Level, again.Unspent));
            }
            // Nobody can have one point more than they earned.
            foreach (var kind in Character.Attributes)
                if (you.Unspent == 0) Assert.False(new Character().TryRestore(you.State.With(kind, you.State[kind] + 1)));
        });

    [Fact]
    public void Nobody_can_be_what_the_rules_dont_allow()
    {
        var most = Character.ExperienceFor(Character.TopLevel);
        CharacterState[] wrong =
        [
            new((CharacterClass)9, 0), new(CharacterClass.Smith, -1), new(CharacterClass.Smith, most + 1), new(CharacterClass.Smith, most, Skill: 10), new(CharacterClass.Smith, most, Strength: -1, Agility: 1),
            new(CharacterClass.Smith, 39, Agility: 1), new(CharacterClass.None, most, Agility: 1), new(CharacterClass.Smith, most, int.MaxValue, int.MaxValue, 2),
        ];
        var you = new Character();
        Assert.All(wrong, state => Assert.False(you.TryRestore(state)));
        Assert.Equal(default, you.State);
        Assert.True(you.TryRestore(new(CharacterClass.Smith, 40, Agility: 1)));
        Assert.True(you.Learn(int.MaxValue));
        Assert.False(you.Learn(int.MaxValue));
        Assert.Equal((Character.TopLevel, most), (you.Level, you.Experience));
    }

    [Fact]
    public void Only_what_someone_is_able_to_use_is_any_use_to_them()
    {
        var (journey, _, _, _) = Any.NewJourney();
        var you = journey.Character;
        foreach (var gear in Enum.GetValues<Gear>()) foreach (var grade in new[] { gear < Gear.Helm ? Grade.Stone : Grade.Hide, Grade.Iron }) journey.Pack.Add(new Item(gear, grade));
        Item sword = new(Gear.Sword, Grade.Iron), spear = new(Gear.Spear, Grade.Stone);
        Assert.Equal((Grade.Stone, Grade.Hide), (journey.Best(Gear.Pick), journey.Best(Gear.Mail)));
        Assert.Equal((default, spear), (Hold(sword), Hold(spear)));
        var armor = Tools.Armor(journey.Pack, you);
        Assert.Equal(new Outfit(spear, Grade.Hide, Grade.Hide, Grade.Hide), Outfit.Of(journey));

        // Iron asks for six. Each attribute opens its own gear and nobody else's.
        Any.School(you, CharacterClass.Fighter);
        Assert.Equal((Grade.Iron, Grade.Stone, Grade.Hide), (journey.Best(Gear.Sword), journey.Best(Gear.Spear), journey.Best(Gear.Helm)));
        Assert.Equal((sword, armor), (Hold(sword), Tools.Armor(journey.Pack, you)));
        while (you[AttributeKind.Toughness] < 6) you.TryRaise(AttributeKind.Toughness);
        Assert.Equal((Grade.Iron, Grade.Iron, Grade.Hide, Grade.Stone), (journey.Best(Gear.Helm), journey.Best(Gear.Mail), journey.Best(Gear.Boots), journey.Best(Gear.Axe)));
        Assert.True(Tools.Armor(journey.Pack, you) > armor);
        while (you[AttributeKind.Agility] < 6) you.TryRaise(AttributeKind.Agility);
        while (you[AttributeKind.Skill] < 6) you.TryRaise(AttributeKind.Skill);
        Assert.All(Enum.GetValues<Gear>(), gear => Assert.Equal(Grade.Iron, journey.Best(gear)));

        Item Hold(Item item)
        {
            journey.Step(new Intent { Holding = item }, Journey.Tick);
            return journey.Held;
        }
    }

    [Theory]
    [InlineData(Mode.Normal)]
    [InlineData(Mode.Hardcore)]
    public void What_is_too_much_to_carry_lies_at_your_feet_whatever_the_mode(Mode mode)
    {
        var realm = Any.NewRealm(mode: mode);
        var ash = Any.Enter(realm, "ash");
        for (var n = 0; n < 60; n++) realm.Act(ash, new Intent());
        var told = new List<Notice>();
        realm.Told += (_, notice) => told.Add(notice);
        var (journey, limit) = (ash.Journey, 600);
        Assert.Equal(limit, journey.Character.Carries);
        journey.Pack.Add(Tile.Gold, 100);
        var spot = new Spot(journey.Body.Column + 1, journey.ColumnAt(journey.Body.Column + 1).Surface);
        var dug = (Item)journey.TileAt(spot.X, spot.Row).Yield();
        for (var n = 0; n < 200 && journey.TileAt(spot.X, spot.Row).IsSolid(); n++) realm.Act(ash, new Intent { Dig = spot });
        Assert.Equal((0, 1), (journey.Pack[dug], Any.Lying(realm, dug)));
        Assert.Contains(new Notice(NoticeKind.Spilled), told);
        realm.PickUp(ash);
        Assert.Equal(new Notice(NoticeKind.Found, "ash", 2), told[^1]);
        Assert.Equal(1, Any.Lying(realm, dug));

        // Put some gold down on top of it, and there is room for what was there. What is worth most comes up first.
        realm.Drop(ash, Tile.Gold, 40);
        Assert.Equal((60, 40), (journey.Pack[Tile.Gold], Any.Lying(realm, Tile.Gold)));
        journey.Pack.Add(Good.Dust, 100);
        realm.PickUp(ash);
        Assert.Equal((83, 17, 0), (journey.Pack[Tile.Gold], Any.Lying(realm, Tile.Gold), journey.Pack[dug]));
        Assert.Equal(new Notice(NoticeKind.Found, "ash", 1), told[^1]);
        Assert.Single(realm.Bundles);

        // Being stronger is all it takes.
        Any.School(journey.Character, CharacterClass.Fighter);
        realm.PickUp(ash);
        Assert.Equal((100, 1), (journey.Pack[Tile.Gold], journey.Pack[dug]));
        Assert.Equal(new Notice(NoticeKind.Found, "ash", 0), told[^1]);
        Assert.Empty(realm.Bundles);
        foreach (var nonsense in new[] { 0, -5, int.MinValue }) realm.Drop(ash, Tile.Gold, nonsense);
        realm.Drop(ash, Tile.ClaimStone, 1);
        Assert.Empty(realm.Bundles);
    }

    [Fact]
    public void Nobody_can_bury_what_others_dropped_by_dropping_more()
    {
        var realm = Any.NewRealm();
        realm.Leave("birch", Any.Middle, 7.5, 300, [(Tile.Gold, 2)]);
        var ash = Any.Enter(realm, "ash");
        ash.Journey.Pack.Add(Tile.Dirt, 700);
        for (var n = 0; n < 600; n++)
        {
            ash.Journey.Body.State = ash.Journey.Body.State with { X = 20 + 4 * n };
            realm.Drop(ash, Tile.Dirt, 1);
        }
        Assert.Equal(Realm.MostBundlesEach + 1, realm.Bundles.Count);
        Assert.Contains(realm.Bundles, b => b.Whose == "birch");
        // One heap however much is let go of in one place.
        for (var n = 0; n < 50; n++) realm.Drop(ash, Tile.Dirt, 1);
        Assert.Equal((Realm.MostBundlesEach + 1, 51), (realm.Bundles.Count, realm.Bundles[^1].Holds.Single().Count));
    }

    [Fact]
    public void Bringing_beasts_down_teaches_and_what_they_leave_is_never_lost()
    {
        var realm = Any.NewRealm();
        var ash = Any.Enter(realm, "ash");
        ash.Journey.Pack.Add(Tile.Gold, 100);
        for (var n = 0; n < 60; n++) realm.Act(ash, new Intent());
        var told = new List<Notice>();
        realm.Told += (_, notice) => told.Add(notice);
        var learnt = 0;
        while (ash.Journey.Character.Level < 2)
        {
            var beast = realm.Loose(BeastKind.Tusker, Any.Middle, ash.Journey.Body.X + 1.5, ash.Journey.Body.Feet);
            for (var n = 0; n < 60 * 30 && beast.Health > 0; n++) realm.Act(ash, new Intent { Strike = new Spot(beast.Body.Column, (int)beast.Body.Waist) });
            Assert.True(beast.Experience > 0);
            learnt += beast.Experience;
            Assert.Equal(learnt, ash.Journey.Character.Experience);
        }
        Assert.Contains(new Notice(NoticeKind.Levelled, A: 2), told);
        var kills = told.Count(n => n.Kind == NoticeKind.Spoils && Item.TryRead((ushort)n.A, out var gained) && gained == Good.Hide);
        Assert.Equal((0, (long)3 * kills), (ash.Journey.Pack[Good.Hide], Any.Lying(realm, Good.Hide)));
        Assert.Equal((long)3 * kills, Any.Lying(realm, Good.Meat));
        Assert.Equal((long)2 * kills, Any.Lying(realm, Good.Bone));
        Assert.Equal((long)2 * kills, Any.Lying(realm, Good.Money));
        Assert.Equal(Character.PointsEach, ash.Journey.Character.Unspent);
    }

    [Fact]
    public void A_way_to_look_is_any_combination_of_the_choices_and_nothing_else() =>
        Gen.Select(Gen.Int[0, 15].Array[Looks.Features.Count], Gen.ULong[0, 15]).Sample((digits, beyond) =>
        {
            var code = digits.Select((digit, n) => (ulong)digit << 4 * n).Aggregate(0UL, (a, b) => a | b) | beyond << 4 * digits.Length;
            var isSound = beyond == 0 && Looks.Features.All(f => digits[(int)f] < Looks.Choices(f));
            Assert.Equal(isSound, Looks.TryRead(code, out var looks));
            if (!isSound) Assert.Equal(default, looks);
            else Assert.All(Looks.Features, f => Assert.Equal(digits[(int)f], looks[f]));
        });

    [Fact]
    public void Changing_one_thing_about_how_you_look_changes_only_that() =>
        Gen.Select(Gen.Int, Gen.Int[0, Looks.Features.Count - 1], Gen.Int[0, 15]).Sample((seed, which, choice) =>
        {
            var (before, feature) = (Looks.Any(new Random(seed)), (Feature)which);
            Assert.True(Looks.TryRead(before.Code, out _));
            if (choice >= Looks.Choices(feature))
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => before.With(feature, choice));
                return;
            }
            var after = before.With(feature, choice);
            Assert.Equal(choice, after[feature]);
            Assert.All(Looks.Features.Where(f => f != feature), f => Assert.Equal(before[f], after[f]));
        });

    [Fact]
    public void Whoever_hasnt_said_how_they_look_is_the_same_on_every_computer()
    {
        // Worked out from nothing but the name, now and always, or two screens would show different people.
        Assert.Equal((0x43233702E001UL, 0x54193406E020UL), (Looks.Of("ash").Code, Looks.Of("birch").Code));
        Assert.All(new[] { "", "a", "Walker 217", "\u00c9lodie" }, name =>
        {
            Assert.True(Looks.TryRead(Looks.Of(name).Code, out var looks));
            // Nobody is given a hat they didn't ask for, long ears, or a skin that nobody is born with.
            Assert.Equal(((int)Hat.None, 0), (looks[Feature.Hat], looks[Feature.Ears]));
            Assert.True(looks[Feature.Skin] < Looks.BornWith);
        });
    }

    [Fact]
    public void How_you_look_can_change_at_any_time_and_changes_nothing_else()
    {
        var you = new Character();
        foreach (var seed in Enumerable.Range(0, 6))
        {
            if (seed == 3) Any.School(you, CharacterClass.Warden, (AttributeKind.Toughness, 9));
            var (before, news) = (you.State, you.Changes);
            var looks = Looks.Any(new Random(seed));
            you.Dress(looks);
            Assert.Equal((before with { Looks = looks }, news + 1), (you.State, you.Changes));
            you.Dress(looks);
            Assert.Equal(news + 1, you.Changes);
        }
    }
}
