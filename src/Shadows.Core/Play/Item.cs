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

    public int CompareTo(Item other) => Code.CompareTo(other.Code);
}
