using System.Collections.Immutable;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>One thing that can be made, where, and from what.</summary>
/// <param name="Level">How far the bench must have been upgraded.</param>
public sealed record Recipe(Station At, int Level, Item Makes, int Count, IReadOnlyList<(Item Item, int Count)> Needs)
{
    /// <summary>How much skill it asks of whoever makes it.</summary>
    public int Skill => Makes.AsGear is var (_, grade) ? grade.Asks()
        : Makes.AsPart is Part.Wire or Part.Button or Part.Burner ? Grade.Copper.Asks() : IsWorking ? Grade.Iron.Asks()
        : Makes.AsTile switch { Tile.Glass => Grade.Copper.Asks(), Tile.BoundBrick => Grade.Iron.Asks(), _ => 0 };

    /// <summary>It is for buildings that work, which are a builder's business from beginning to end.</summary>
    private bool IsWorking => Makes == Item.Cutter || Makes.AsPart?.IsForBuilders() == true || Makes.AsTile is Tile.Platform or Tile.Cart;

    /// <summary>
    /// The one class that can make it, or none if anyone can. Every metal can be worked plain by anyone, and each opens the
    /// next, so nobody playing alone is ever stuck for want of somebody else.
    /// </summary>
    public CharacterClass Master =>
        Makes == Tile.BoundBrick || IsWorking || (Makes.AsGear is var (_, grade) && grade >= Grade.Copper && grade.Making().Enhanced) ? Craft.MasterOf(At) : CharacterClass.None;
}

/// <summary>
/// Everything that can be made. Gear is worked out from a few rules and not listed, so a new metal is one more
/// <see cref="Grade"/> and one more level on each bench.
/// </summary>
public static class Craft
{
    private static readonly Dictionary<Station, IReadOnlyList<Recipe>> ByStation;

    static Craft()
    {
        All = [.. ByHand(), .. AtBenches(), .. ForBuilders(), .. Enum.GetValues<Station>().SelectMany(OfGear)];
        ByStation = Enum.GetValues<Station>().ToDictionary(s => s, s => (IReadOnlyList<Recipe>)[.. All.Where(r => r.At == s).OrderBy(r => r.Level)]);
    }

    /// <summary>In an order that is the same for everyone on the same version, so one can be asked for by its place.</summary>
    public static ImmutableArray<Recipe> All { get; }

    public static IReadOnlyList<Recipe> At(Station station) => ByStation[station];

    /// <summary>Whose craft a bench is for.</summary>
    public static CharacterClass MasterOf(Station station) => station switch
    {
        Station.WeaponBench => CharacterClass.Fighter,
        Station.ArmorBench => CharacterClass.Warden,
        Station.AdvancedBench => CharacterClass.Smith,
        Station.BuilderBench => CharacterClass.Builder,
        _ => CharacterClass.None,
    };

    public static int TopLevel(Station station) => station switch { Station.WorkBench or Station.BuilderBench => 3, Station.AdvancedBench => 12, Station.WeaponBench or Station.ArmorBench => 7, _ => 1 };

    public static Tile Bench(Station station, int level)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(level, TopLevel(station));
        return (Tile)(level - 1 + (byte)(station switch
        {
            Station.WorkBench => Tile.WorkBench1,
            Station.AdvancedBench => Tile.AdvancedBench1,
            Station.WeaponBench => Tile.WeaponBench1,
            Station.ArmorBench => Tile.ArmorBench1,
            Station.BuilderBench => Tile.BuilderBench1,
            _ => throw new ArgumentOutOfRangeException(nameof(station), "Hands aren't a bench."),
        }));
    }

    /// <summary>The grades a bench learns to work at one level.</summary>
    public static IReadOnlyList<Grade> GradesAt(Station station, int level) => station switch
    {
        Station.WorkBench => [(Grade)((int)Grade.Wood + level - 1)],
        Station.AdvancedBench => [(Grade)((int)Grade.Copper + level - 1)],
        Station.WeaponBench or Station.ArmorBench when level > 1 => [Metal(level), Metal(level) + 1],
        Station.WeaponBench => [Grade.Wood, Grade.Stone, Grade.EnhancedStone],
        Station.ArmorBench => [Grade.Hide, Grade.EnhancedHide],
        _ => [],
    };

    /// <summary>What it takes to bring a bench up to a level from the one below.</summary>
    public static IReadOnlyList<(Item Item, int Count)> Upgrade(Station station, int level) => (station, level) switch
    {
        (Station.WorkBench, 2) => [(Tile.Wood, 6), (Tile.Stone, 20)],
        (Station.WorkBench, _) => [(Tile.Stone, 30), (Tile.Coal, 12)],
        (Station.BuilderBench, 2) => [(Tile.Stone, 30), (Tile.Coal, 8)],
        (Station.BuilderBench, _) => [(Tile.Brick, 20), (Tile.Iron, 10)],
        (Station.AdvancedBench, _) when GradesAt(station, level)[0].Making() is { Enhanced: true } better => [(better.Stuff, 12), (Tile.Coal, 8)],
        (Station.AdvancedBench, _) => [(Before(GradesAt(station, level)[0]), 10), (GradesAt(station, level)[0].Making().Stuff, 12)],
        (Station.WeaponBench or Station.ArmorBench, 2) => [(Tile.Stone, 20), (Tile.Copper, 12)],
        (Station.WeaponBench or Station.ArmorBench, _) => [(Before(Metal(level)), 10), (Metal(level).Making().Stuff, 12)],
        _ => throw new ArgumentOutOfRangeException(nameof(station), "That can't be upgraded."),
    };

    private static Grade Metal(int level) => (Grade)((int)Grade.Copper + 2 * (level - 2));

    private static Item Before(Grade grade) => (grade - 1).Making().Stuff;

    private static IEnumerable<Recipe> ByHand() => [new(Station.Hands, 1, Tile.WorkBench1, 1, [(Tile.Wood, 12)])];

    private static IEnumerable<Recipe> AtBenches() =>
    [
        new(Station.WorkBench, 1, Tile.BuilderBench1, 1, [(Tile.Wood, 10), (Tile.Stone, 10)]),
        new(Station.WorkBench, 1, Tile.WeaponBench1, 1, [(Tile.Wood, 10), (Tile.Stone, 10)]),
        new(Station.WorkBench, 1, Tile.ArmorBench1, 1, [(Tile.Wood, 10), (Good.Hide, 6)]),
        new(Station.WorkBench, 1, Tile.Chest, 1, [(Tile.Wood, 10)]),
        new(Station.WorkBench, 3, Tile.AdvancedBench1, 1, [(Tile.Wood, 20), (Tile.Stone, 20), (Tile.Copper, 12)]),
    ];

    private static IEnumerable<Recipe> ForBuilders() =>
    [
        new(Station.BuilderBench, 1, Tile.Ladder, 4, [(Tile.Wood, 2)]),
        new(Station.BuilderBench, 1, Tile.Door, 3, [(Tile.Wood, 4)]),
        new(Station.BuilderBench, 1, Tile.Lamp, 1, [(Tile.Wood, 1), (Tile.Coal, 1)]),
        new(Station.BuilderBench, 1, Tile.Lamp, 3, [(Tile.Wood, 1), (Good.Dust, 1)]),
        new(Station.BuilderBench, 1, Tile.Lamp, 1, [(Tile.Wood, 1), (Good.Meat, 2)]),
        new(Station.BuilderBench, 2, Tile.Brick, 4, [(Tile.Stone, 6)]),
        new(Station.BuilderBench, 2, Tile.Brick, 4, [(Tile.Clay, 4)]),
        new(Station.BuilderBench, 2, Tile.Glass, 4, [(Tile.Sand, 4), (Tile.Coal, 1)]),
        new(Station.BuilderBench, 3, Tile.BoundBrick, 4, [(Tile.Brick, 4), (Tile.Iron, 1)]),
        new(Station.BuilderBench, 1, Part.BackWall, 4, [(Tile.Wood, 2)]),
        new(Station.BuilderBench, 2, Part.Wire, 10, [(Tile.Copper, 2), (Good.Fiber, 4)]),
        new(Station.BuilderBench, 2, Item.Cutter, 1, [(Tile.Copper, 3), (Tile.Wood, 1)]),
        new(Station.BuilderBench, 2, Part.Button, 1, [(Tile.Copper, 1), (Tile.Stone, 1)]),
        new(Station.BuilderBench, 2, Part.Button, 1, [(Tile.Copper, 1), (Good.Bone, 1)]),
        new(Station.BuilderBench, 3, Part.Detector, 1, [(Tile.Copper, 3), (Tile.Glass, 1)]),
        new(Station.BuilderBench, 3, Part.WallTrack, 6, [(Tile.Iron, 1), (Tile.Wood, 2)]),
        new(Station.BuilderBench, 3, Part.GroundTrack, 6, [(Tile.Iron, 1), (Tile.Wood, 2)]),
        new(Station.BuilderBench, 3, Tile.Platform, 2, [(Tile.Iron, 1), (Tile.Wood, 3)]),
        new(Station.BuilderBench, 3, Tile.Cart, 2, [(Tile.Iron, 1), (Tile.Wood, 3)]),
        new(Station.BuilderBench, 3, Part.WallRotator, 1, [(Tile.Iron, 4), (Tile.Copper, 2)]),
        new(Station.BuilderBench, 3, Part.FloorRotator, 1, [(Tile.Iron, 4), (Tile.Copper, 2)]),
        new(Station.BuilderBench, 3, Part.WallSpinner, 1, [(Tile.Iron, 4), (Tile.Copper, 4)]),
        new(Station.BuilderBench, 3, Part.FloorSpinner, 1, [(Tile.Iron, 4), (Tile.Copper, 4)]),
        new(Station.BuilderBench, 2, Part.Burner, 1, [(Tile.Stone, 12), (Tile.Copper, 4)]),
        new(Station.BuilderBench, 3, Part.WindGenerator, 1, [(Tile.Wood, 6), (Tile.Iron, 2), (Tile.Copper, 4)]),
        new(Station.BuilderBench, 3, Part.SolarPanel, 1, [(Tile.Glass, 4), (Tile.Silver, 2), (Tile.Copper, 2)]),
        new(Station.BuilderBench, 3, Part.WaterWheel, 1, [(Tile.Wood, 10), (Tile.Iron, 2), (Tile.Copper, 4)]),
        new(Station.BuilderBench, 3, Part.Grinder, 1, [(Tile.Stone, 12), (Tile.Iron, 4)]),
    ];

    private static IEnumerable<Recipe> OfGear(Station station)
    {
        Gear[] kinds = station switch
        {
            Station.WorkBench or Station.AdvancedBench => [Gear.Pick, Gear.Axe, Gear.Shovel],
            Station.WeaponBench => [Gear.Sword, Gear.Spear],
            Station.ArmorBench => [Gear.Helm, Gear.Mail, Gear.Boots],
            _ => [],
        };
        return from level in Enumerable.Range(1, TopLevel(station))
               from grade in GradesAt(station, level)
               from kind in kinds
               select new Recipe(station, level, new Item(kind, grade), 1, Needs(kind, grade));
    }

    /// <summary>So much of what it is made of, half as much again and some coal to enhance it, and a haft or straps. Umbrite wants a haft of bone.</summary>
    private static (Item, int)[] Needs(Gear kind, Grade grade)
    {
        var haft = grade >= Grade.Umbrite ? (Item)Good.Bone : Tile.Wood;
        var (much, with, some) = kind switch
        {
            Gear.Pick => (6, haft, 3),
            Gear.Axe => (5, haft, 3),
            Gear.Shovel => (4, haft, 3),
            Gear.Sword => (7, haft, 1),
            Gear.Spear => (4, haft, 5),
            Gear.Helm => (5, (Item)Good.Hide, 1),
            Gear.Mail => (10, Good.Hide, 3),
            _ => (4, Good.Hide, 1),
        };
        var making = grade.Making();
        var needs = new List<(Item Item, int Count)> { (making.Stuff, making.Enhanced ? (much * 3 + 1) / 2 : much), (with, some) };
        // Hide won't take fire, so it is hardened with shell.
        if (making.Enhanced) needs.Add((making.Stuff == Good.Hide ? Good.Shell : Tile.Coal, (much + 1) / 2));
        return [.. needs.GroupBy(n => n.Item).Select(g => (g.Key, g.Sum(n => n.Count)))];
    }
}
