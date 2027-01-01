using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

public class BeltTests
{
    private static readonly Item[] Things = [Tile.Wood, Tile.Stone, Tile.Lamp, Tile.Chest, Tile.WorkBench1, Tile.ClaimStone, Good.Hide, Good.Fiber, Part.Wire, Part.Button, Part.WallTrack, Item.Cutter,
        new(Gear.Sword, Grade.Wood), new(Gear.Sword, Grade.Iron), new(Gear.Spear, Grade.Stone), new(Gear.Pick, Grade.Stone), new(Gear.Pick, Grade.Copper), new(Gear.Mail, Grade.Iron)];

    private static readonly Item Sword = new(Gear.Sword, Grade.Wood), Better = new(Gear.Sword, Grade.Stone);

    private static int Usual(int across) => Belt.UsualRow * Belt.Across + across;

    private static (BeltKeeper Keeper, Pack Pack, Character Who) New(CharacterClass what = CharacterClass.Builder, Belt? belt = null)
    {
        var who = Character.Beginning(what);
        return (new BeltKeeper(belt), new Pack(), who);
    }

    [Fact]
    public void However_it_is_arranged_nothing_has_two_places_and_nothing_else_moves() =>
        Gen.Select(Gen.Int[0, Belt.Places - 1], Gen.Int[0, Things.Length - 1], Gen.Int[0, 5]).Array[1, 60].Sample(acts =>
        {
            var belt = Belt.Empty;
            foreach (var (place, which, act) in acts)
            {
                var (before, item) = (belt, Things[which]);
                belt = act == 0 ? belt.Without(item) : belt.With(place, item);
                Assert.Equal(act == 0 ? null : place, belt.PlaceOf(item));
                // What was there has gone to where this came from.
                if (act > 0 && before.PlaceOf(item) is { } from && from != place) Assert.Equal(before[place], belt[from]);
                for (var p = 0; p < Belt.Places; p++) if (p != place && p != before.PlaceOf(item)) Assert.Equal(before[p], belt[p]);
                Assert.Equal(belt, Belt.From(belt.List));
            }
        });

    [Fact]
    public void What_is_asked_for_more_than_once_is_needed_that_many_times()
    {
        var pack = new Pack();
        pack.Add(Tile.Wood, 3);
        Assert.True(pack.Holds([(Tile.Wood, 2), (Tile.Wood, 1)]));
        Assert.False(pack.Holds([(Tile.Wood, 2), (Tile.Wood, 2)]));
        Assert.False(pack.TryTake([(Tile.Wood, 2), (Tile.Wood, 2)]));
        Assert.Equal(3, pack[Tile.Wood]);
        Assert.True(pack.TryTake([(Tile.Wood, 1), (Tile.Wood, 2)]));
        Assert.Equal(0, pack[Tile.Wood]);
    }

    [Fact]
    public void New_belts_find_a_place_and_leave_the_first_empty()
    {
        var (keeper, pack, who) = New();
        foreach (var item in new Item[] { Tile.Stone, Tile.Wood, Sword, Item.Cutter, Tile.Coal, Good.Hide, Part.Wire, new(Gear.Pick, Grade.Wood), new(Gear.Boots, Grade.Hide) }) pack.Add(item, 3);
        keeper.Look(pack, who, default);
        // Weapons and the like come first. What is worked, worn or used without asking has no need of a place.
        Assert.Equal([default, Sword, Item.Cutter, Tile.Stone, Tile.Wood, default, default, default, default, Tile.ClaimStone], keeper.Belt.List.Skip(Usual(0)));
        Assert.All(keeper.Belt.List.Take(Usual(0)), i => Assert.True(i.IsNothing));

        // When that row is full they go on to the others, from the top.
        Item[] more = [Tile.Dirt, Tile.Sand, Tile.Lamp, Tile.Brick, Tile.Glass, Tile.Ladder];
        foreach (var item in more) pack.Add(item);
        keeper.Look(pack, who, default);
        Assert.Equal((Usual(8), 0, 1), (keeper.Belt.PlaceOf(Tile.Brick), keeper.Belt.PlaceOf(Tile.Glass), keeper.Belt.PlaceOf(Tile.Ladder)));
        // They keep their places when they run out, and have them still when there are more.
        pack.TryTake(Tile.Wood, 3);
        keeper.Look(pack, who, default);
        Assert.Equal(Usual(4), keeper.Belt.PlaceOf(Tile.Wood));
    }

    [Fact]
    public void What_a_player_has_arranged_is_never_moved_or_put_back()
    {
        var (keeper, pack, who) = New();
        foreach (var item in new Item[] { Tile.Wood, Tile.Stone, Part.Button, Tile.WorkBench1 }) pack.Add(item);
        keeper.Look(pack, who, default);
        keeper.Arrange(keeper.Belt.With(12, Part.Button).With(0, Good.Fiber).Without(Tile.Wood));
        var arranged = keeper.Belt;
        // All of it runs out, and there is more of it again.
        foreach (var held in new[] { false, true })
        {
            foreach (var item in new Item[] { Tile.Wood, Tile.Stone, Part.Button }) if (held) pack.Add(item, 2); else pack.TryTake(item);
            keeper.Look(pack, who, default);
            Assert.Equal(arranged, keeper.Belt);
        }
        // A bench that was only ever given a place has none once it has been set down, and is out of hand.
        pack.TryTake(Tile.WorkBench1);
        keeper.Look(pack, who, Tile.WorkBench1);
        Assert.Equal(arranged, keeper.Belt);
        keeper.Look(pack, who, default);
        Assert.Equal(arranged.Without(Tile.WorkBench1), keeper.Belt);
        // Put back by hand, what was taken off is looked after like anything else.
        keeper.Arrange(keeper.Belt.With(20, Tile.Wood));
        Assert.Equal(20, keeper.Belt.PlaceOf(Tile.Wood));
    }

    [Fact]
    public void Someone_who_comes_back_finds_it_as_they_left_it_and_only_what_is_new_is_added()
    {
        var (keeper, pack, who) = New(belt: Belt.Empty.With(5, Tile.Wood));
        foreach (var item in new Item[] { Tile.Wood, Tile.Stone }) pack.Add(item);
        keeper.Look(pack, who, default);
        Assert.Equal(Belt.Empty.With(5, Tile.Wood), keeper.Belt);
        pack.Add(Tile.Glass);
        keeper.Look(pack, who, default);
        Assert.Equal(Belt.Empty.With(5, Tile.Wood).With(Usual(1), Tile.Glass), keeper.Belt);
    }

    [Fact]
    public void Something_better_of_the_same_kind_has_the_place_of_the_one_before_it()
    {
        var (keeper, pack, who) = New(CharacterClass.Fighter);
        pack.Add(Sword);
        keeper.Look(pack, who, default);
        // Taken off and put back by hand, it is as if it had never been off.
        keeper.Arrange(keeper.Belt.Without(Sword));
        keeper.Arrange(keeper.Belt.With(7, Sword).With(8, new Item(Gear.Pick, Grade.Wood)));
        pack.Add(Better);
        pack.Add(new Item(Gear.Pick, Grade.Stone));
        keeper.Look(pack, who, default);
        Assert.Equal((7, 8, null), (keeper.Belt.PlaceOf(Better), keeper.Belt.PlaceOf(new Item(Gear.Pick, Grade.Stone)), keeper.Belt.PlaceOf(Sword)));
        // One that is worse is no news to anyone who still has the better one, and is to someone who hasn't.
        pack.TryTake(Sword);
        keeper.Look(pack, who, default);
        pack.Add(Sword);
        keeper.Look(pack, who, default);
        Assert.Null(keeper.Belt.PlaceOf(Sword));
        foreach (var sword in new[] { Sword, Better }) pack.TryTake(sword);
        keeper.Look(pack, who, default);
        pack.Add(Sword);
        keeper.Look(pack, who, default);
        Assert.Equal((7, Usual(1)), (keeper.Belt.PlaceOf(Better), keeper.Belt.PlaceOf(Sword)));
        // And one they aren't able to use is none at all.
        pack.Add(new Item(Gear.Sword, Grade.EnhancedCrystal));
        keeper.Look(pack, who, default);
        Assert.Null(keeper.Belt.PlaceOf(new Item(Gear.Sword, Grade.EnhancedCrystal)));
    }

    [Fact]
    public void Becoming_a_builder_brings_a_builders_things_to_hand()
    {
        var (keeper, pack, who) = New(CharacterClass.None);
        foreach (var item in new Item[] { Item.Cutter, Part.Button, Part.BackWall }) pack.Add(item);
        keeper.Look(pack, who, default);
        Assert.Equal((null, null, Usual(1)), (keeper.Belt.PlaceOf(Item.Cutter), keeper.Belt.PlaceOf(Part.Button), keeper.Belt.PlaceOf(Part.BackWall)));
        Assert.True(who.TryChoose(CharacterClass.Builder));
        keeper.Look(pack, who, default);
        Assert.Equal((Usual(2), Usual(3)), (keeper.Belt.PlaceOf(Item.Cutter), keeper.Belt.PlaceOf(Part.Button)));
    }

    [Fact]
    public void When_every_place_is_taken_only_one_nobody_chose_is_given_up()
    {
        Item[] many = [.. Enumerable.Range(1, 600).Select(code => Item.TryRead((ushort)code, out var item) ? item : default)
            .Where(i => !i.IsNothing && i.AsGear is null && i != Tile.ClaimStone && i != Tile.Glass && i != Tile.Lamp && i != Tile.Brick)];
        // All of it has a place that was chosen by hand, but for one that is free.
        var belt = Belt.Empty.With(Usual(0), Tile.ClaimStone);
        for (var place = 0; place < Belt.Places - 2; place++) belt = belt.With(place < Usual(0) ? place : place + 1, many[place]);
        var (keeper, pack, who) = New(belt: belt);
        keeper.Look(pack, who, default);
        Come(Tile.Glass);
        Assert.Equal(belt.With(Usual(9), Tile.Glass), keeper.Belt);
        Come(Tile.Lamp);
        Assert.Null(keeper.Belt.PlaceOf(Tile.Lamp));
        // Everything there has run out but the lamps, and only the glass was never put where it is by hand.
        pack.TryTake(Tile.Glass);
        Come(Tile.Brick);
        Assert.Equal(belt.With(Usual(9), Tile.Brick), keeper.Belt);

        void Come(Item item)
        {
            pack.Add(item);
            keeper.Look(pack, who, default);
        }
    }

    [Fact]
    public void Nobody_can_say_that_one_thing_has_two_places_or_that_there_are_more_places_than_there_are()
    {
        var places = Belt.Empty.With(3, Tile.Wood).List.ToArray();
        Assert.NotNull(Belt.From(places));
        Assert.Null(Belt.From([.. places, default]));
        Assert.Null(Belt.From(places[1..]));
        places[30] = Tile.Wood;
        Assert.Null(Belt.From(places));
    }
}
