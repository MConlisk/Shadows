using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>What beasts and plants leave behind, and what people pay with. Stored as a byte: add new ones at the end.</summary>
public enum Good : byte
{
    Hide,
    Shell,
    /// <summary>What a wisp leaves. It goes on glowing.</summary>
    Dust,
    /// <summary>Tough stems, from wherever grass is dug up. Copper is wound round them to make wire.</summary>
    Fiber,
    /// <summary>From bones. Nothing else holds umbrite, which eats through wood.</summary>
    Bone,
    /// <summary>Flesh. It makes a lamp burn, and there is always some on a beast that had a body.</summary>
    Meat,
    /// <summary>Paper notes. Every vendor asks for them, and beasts leave them behind.</summary>
    Money,
}

/// <summary>Things made to be used and not to build with. Stored as a byte: add new ones at the end.</summary>
public enum Gear : byte
{
    Pick,
    Axe,
    Shovel,
    Sword,
    Spear,
    Helm,
    Mail,
    Boots,
    /// <summary>For wire. It is all one grade, and only a builder can use it.</summary>
    Cutter,
}

/// <summary>What gear is made of and how well, worst to best. Tools and weapons are never hide, and armor is never wood or stone.</summary>
public enum Grade : byte
{
    Wood,
    Stone,
    EnhancedStone,
    Hide,
    EnhancedHide,
    Copper,
    EnhancedCopper,
    Iron,
    EnhancedIron,
    Silver,
    EnhancedSilver,
    Gold,
    EnhancedGold,
    Crystal,
    EnhancedCrystal,
    /// <summary>There is nothing better, and no way to come by it but to go where the corruption is.</summary>
    Umbrite,
    EnhancedUmbrite,
}

/// <summary>
/// Anything that can be carried: a square of land, something a beast left, gear, a part to put on a wall, or a card that
/// somebody has had sealed. All of them fit in one small number, which is how they are saved and sent.
/// </summary>
public readonly record struct Item : IComparable<Item>
{
    private const int Goods = 256, Gears = 512, GradesEach = 32, Parts = Gears + 256 * GradesEach, Policies = 0x4000, Cards = 0x8000;
    /// <summary>As many sealed cards as there can be at once.</summary>
    internal const int MostSealed = 0x7FFF;
    /// <summary>As many insurance cards as there can be at once.</summary>
    internal const int MostPolicies = 0x4000;

    private Item(int code) => Code = (ushort)code;

    public Item(Gear gear, Grade grade) : this(Gears + (int)gear * GradesEach + (int)grade) { }

    public ushort Code { get; }

    public static implicit operator Item(Tile tile) => new((int)tile);
    public static implicit operator Item(Good good) => new(Goods + (int)good);
    public static implicit operator Item(Part part) => new(Parts + (int)part);

    public static readonly Item Cutter = new(Gear.Cutter, Grade.Copper);

    /// <summary>Nothing in hand.</summary>
    public bool IsNothing => Code == 0;

    public Tile? AsTile => Code < Goods ? (Tile)Code : null;
    public Good? AsGood => Code is >= Goods and < Gears ? (Good)(Code - Goods) : null;
    public (Gear Gear, Grade Grade)? AsGear => Code is >= Gears and < Parts ? ((Gear)((Code - Gears) / GradesEach), (Grade)((Code - Gears) % GradesEach)) : null;

    public Part? AsPart => Code is >= Parts and < Policies ? (Part)(Code - Parts) : null;

    /// <summary>Which sealed card it is. What is on it, a <see cref="SealedBook"/> knows.</summary>
    public int? AsSealed => Code >= Cards ? Code - Cards : null;

    /// <summary>Which insurance card it is. What is on it, a <see cref="PolicyBook"/> knows.</summary>
    public int? AsPolicy => Code is >= Policies and < Policies + MostPolicies ? Code - Policies : null;

    internal static Item Sealed(int number) => new(Cards + number);

    internal static Item Policy(int number) => new(Policies + number);

    /// <summary>Reads a number from a save or a stranger. False if it isn't anything.</summary>
    public static bool TryRead(ushort code, out Item item)
    {
        item = new Item(code);
        // Checked before it is narrowed to a byte, or numbers past the last kind of gear would pass for the first again.
        return code is < Parts + 256 or (>= Policies and < Policies + MostPolicies) or (>= Cards and < Cards + MostSealed) && item switch
        {
            { AsTile: { } tile } => Enum.IsDefined(tile),
            { AsGood: { } good } => Enum.IsDefined(good),
            { AsGear: (Gear.Cutter, _) } => item == Cutter,
            { AsGear: var (gear, grade) } => Enum.IsDefined(gear) && Enum.IsDefined(grade),
            { AsPart: { } part } => Enum.IsDefined(part) && part.IsThing(),
            { AsPolicy: not null } => true,
            { AsSealed: not null } => true,
            _ => false,
        };
    }

    /// <summary>How heavy one is. Nothing that is made weighs more than what goes into it, so making things never overloads anyone.</summary>
    public int Weight => this switch
    {
        { AsGear: var (gear, grade) } => (gear, grade is Grade.Hide or Grade.EnhancedHide) switch
        {
            (Gear.Pick or Gear.Axe or Gear.Sword, _) => 8,
            (Gear.Shovel or Gear.Spear, _) => 6,
            (Gear.Mail, false) => 16,
            (Gear.Mail, true) => 8,
            (Gear.Helm, true) => 3,
            (Gear.Boots, true) => 2,
            (Gear.Cutter, _) => 4,
            _ => 5,
        },
        { AsTile: { } tile } => tile switch
        {
            Tile.Lamp or Tile.Ladder => 1,
            Tile.Trunk or Tile.Wood or Tile.Door or Tile.Coal or Tile.Glass or Tile.Snow or Tile.Ash => 2,
            Tile.Brick or Tile.Crystal => 3,
            _ when tile.IsLoose() => 3,
            Tile.Copper or Tile.Iron or Tile.Silver => 5,
            Tile.Gold => 6,
            Tile.Chest => 10,
            Tile.Platform or Tile.Cart => 3,
            _ => tile.IsBench() ? 20 : 4,
        },
        { AsPart: { } part } => part.IsRotator() || part.IsGenerator() || part == Part.Grinder ? 8 : 1,
        _ => 1,
    };

    public int CompareTo(Item other) => Code.CompareTo(other.Code);
}
