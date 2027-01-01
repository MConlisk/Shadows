using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>What sets one grade apart from another.</summary>
/// <param name="Stuff">What it is mostly made of.</param>
/// <param name="Speed">How many times faster its tools dig than wooden ones.</param>
/// <param name="Harm">What a sword of it does.</param>
/// <param name="Armor">What a whole suit of it is worth. A hundred halves a blow.</param>
public sealed record Making(Item Stuff, bool Enhanced, double Speed, double Harm, double Armor);

public static class Grades
{
    // Swords and suits of the same grade are matched, so equals take about ten blows to settle a fight at any grade.
    private static readonly Making[] All =
    [
        new(Tile.Wood, false, 1, 9, 0), new(Tile.Stone, false, 1.35, 12, 0), new(Tile.Stone, true, 1.6, 14, 0),
        new(Good.Hide, false, 1, 0, 25), new(Good.Hide, true, 1, 0, 35),
        new(Tile.Copper, false, 1.9, 17, 45), new(Tile.Copper, true, 2.2, 19, 62),
        new(Tile.Iron, false, 2.5, 22, 90), new(Tile.Iron, true, 2.9, 25, 116),
        new(Tile.Silver, false, 3.3, 29, 152), new(Tile.Silver, true, 3.7, 32, 180),
        new(Tile.Gold, false, 4.2, 36, 215), new(Tile.Gold, true, 4.7, 40, 250),
        new(Tile.Crystal, false, 5.3, 45, 296), new(Tile.Crystal, true, 6, 50, 350),
        new(Tile.Umbrite, false, 6.8, 56, 405), new(Tile.Umbrite, true, 7.6, 62, 460),
    ];

    public static Making Making(this Grade grade) => All[(int)grade];

    /// <summary>How much of an attribute it takes to use a grade, and how much skill to make it. Anyone can manage wood, stone and hide.</summary>
    public static int Asks(this Grade grade) => grade < Grade.Copper ? 0 : Character.AtFirst + 1 + (grade - Grade.Copper);

    /// <summary>The attribute it takes to use something and the least there must be of it, or null if anyone can.</summary>
    public static (AttributeKind Kind, int Least)? ToUse(Item item) => item.AsGear is not var (gear, grade) || gear == Gear.Cutter || grade.Asks() == 0 ? null : (gear switch
    {
        Gear.Sword => AttributeKind.Strength,
        Gear.Spear or Gear.Boots => AttributeKind.Agility,
        Gear.Helm or Gear.Mail => AttributeKind.Toughness,
        _ => AttributeKind.Skill,
    }, grade.Asks());
}

/// <summary>Something to hit with.</summary>
/// <param name="Reach">How far it reaches from the middle of whoever swings it, in squares.</param>
/// <param name="Width">How near its end has to pass.</param>
/// <param name="Time">Seconds from one swing to the next.</param>
public readonly record struct Weapon(double Harm, double Reach, double Width, double Time)
{
    public static readonly Weapon Fists = new(5, 3.4, 1.6, 0.36);

    public static Weapon Of(Item item) => item.AsGear switch
    {
        (Gear.Sword, var grade) => new(grade.Making().Harm, 4.4, 1.9, 0.36),
        // Keeps trouble further off, at the price of a slower and lighter blow.
        (Gear.Spear, var grade) => new(grade.Making().Harm * 0.9, 6.4, 1.3, 0.48),
        _ => Fists,
    };

    public static bool Is(Item item) => item.AsGear is (Gear.Sword or Gear.Spear, _);
}

/// <summary>What digs what. Whoever digs always uses the best tool they carry and are able to use, so there is nothing to choose.</summary>
public static class Tools
{
    /// <summary>The tool for a square, and the least it must be made of. No grade means bare hands will do, slowly.</summary>
    public static (Gear Tool, Grade? Least)? For(Tile tile) => tile switch
    {
        _ when tile.IsLoose() => (Gear.Shovel, null),
        Tile.Trunk or Tile.Wood or Tile.Door or Tile.Ladder or Tile.Platform or Tile.Cart => (Gear.Axe, null),
        Tile.Stone or Tile.ClaimStone or Tile.Brick or Tile.BoundBrick or Tile.OldBrick => (Gear.Pick, null),
        _ when tile.IsTrap() => (Gear.Pick, null),
        Tile.Coal => (Gear.Pick, Grade.Wood),
        // Each metal opens the next one down.
        Tile.Deepstone or Tile.Copper => (Gear.Pick, Grade.Stone),
        Tile.Iron => (Gear.Pick, Grade.Copper),
        Tile.Silver => (Gear.Pick, Grade.Iron),
        Tile.Gold => (Gear.Pick, Grade.Silver),
        Tile.Crystal or Tile.Obsidian => (Gear.Pick, Grade.Gold),
        Tile.Umbrite => (Gear.Pick, Grade.Crystal),
        _ => tile.IsFurniture() ? (Gear.Axe, null) : null,
    };

    /// <param name="natural">
    /// Only rock that was always there is too hard for a poor tool. Whatever one person can put up another can take down,
    /// if it takes them all day, or a newcomer could be walled in for good.
    /// </param>
    public static bool CanBreak(Tile tile, bool natural, Pack pack, Character who) => !natural || For(tile) is not { Least: { } least } need || pack.Best(need.Tool, who) >= least;

    /// <summary>How many times longer or shorter than <see cref="Tiles.DigTime"/> a square takes with what is in this pack.</summary>
    public static double Toil(Tile tile, Pack pack, Character who) =>
        For(tile) is not { } need ? 1 : pack.Best(need.Tool, who) is { } grade ? 1 / grade.Making().Speed : need.Tool == Gear.Pick ? 4 : 2;

    /// <summary>What everything worn is worth together. The best of each is worn without asking.</summary>
    public static double Armor(Pack pack, Character who)
    {
        return Worn(Gear.Helm) * 0.3 + Worn(Gear.Mail) * 0.45 + Worn(Gear.Boots) * 0.25;

        double Worn(Gear piece) => pack.Best(piece, who)?.Making().Armor ?? 0;
    }
}
