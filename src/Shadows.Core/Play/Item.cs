using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>What beasts leave behind. Stored as a byte: add new ones at the end.</summary>
public enum Good : byte
{
    Hide,
    Shell,
    /// <summary>From the wings of a lampmoth. It goes on glowing.</summary>
    Dust,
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
}

/// <summary>
/// Anything that can be carried: a square of land, something a beast left, or gear. All of them fit in one small number,
/// which is how they are saved and sent.
/// </summary>
public readonly record struct Item : IComparable<Item>
{
    private const int Goods = 256, Gears = 512, GradesEach = 32;

    private Item(int code) => Code = (ushort)code;

    public Item(Gear gear, Grade grade) : this(Gears + (int)gear * GradesEach + (int)grade) { }

    public ushort Code { get; }

    public static implicit operator Item(Tile tile) => new((int)tile);
    public static implicit operator Item(Good good) => new(Goods + (int)good);

    /// <summary>Nothing in hand.</summary>
    public bool IsNothing => Code == 0;

    public Tile? AsTile => Code < Goods ? (Tile)Code : null;
    public Good? AsGood => Code is >= Goods and < Gears ? (Good)(Code - Goods) : null;
    public (Gear Gear, Grade Grade)? AsGear => Code >= Gears ? ((Gear)((Code - Gears) / GradesEach), (Grade)((Code - Gears) % GradesEach)) : null;

    /// <summary>Reads a number from a save or a stranger. False if it isn't anything.</summary>
    public static bool TryRead(ushort code, out Item item)
    {
        item = new Item(code);
        // Checked before it is narrowed to a byte, or numbers past the last kind of gear would pass for the first again.
        return code < Gears + 256 * GradesEach && item switch
        {
            { AsTile: { } tile } => Enum.IsDefined(tile),
            { AsGood: { } good } => Enum.IsDefined(good),
            { AsGear: var (gear, grade) } => Enum.IsDefined(gear) && Enum.IsDefined(grade),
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
            _ => 5,
        },
        { AsTile: { } tile } => tile switch
        {
            Tile.Lamp or Tile.Ladder => 1,
            Tile.Trunk or Tile.Wood or Tile.Door or Tile.Coal or Tile.Glass => 2,
            Tile.Turf or Tile.Dirt or Tile.Sand or Tile.Brick or Tile.Crystal => 3,
            Tile.Copper or Tile.Iron or Tile.Silver => 5,
            Tile.Gold => 6,
            Tile.Chest => 10,
            _ => tile.IsBench() ? 20 : 4,
        },
        _ => 1,
    };

    public int CompareTo(Item other) => Code.CompareTo(other.Code);
}
