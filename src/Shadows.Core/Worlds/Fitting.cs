namespace Shadows.Core.Worlds;

/// <summary>
/// What goes on a back wall or on the ground, behind whatever fills the square: the parts that make buildings work.
/// Stored in five bits: add new ones at the end, never renumber, and stop at 31.
/// </summary>
public enum Part : byte
{
    None = 0,
    /// <summary>Joins whatever is in the squares it runs through. It is never the part in a square, but lies in front of one.</summary>
    Wire = 1,
    /// <summary>A wall to hang things on where there is none. Like wire it can share its square with a part.</summary>
    BackWall = 2,
    /// <summary>For a platform, up and down a wall or along it.</summary>
    WallTrack = 3,
    /// <summary>For a cart, over whatever ground it is laid on.</summary>
    GroundTrack = 4,
    /// <summary>Turns what is put on it round where it is, flat against the wall: a drawbridge.</summary>
    WallRotator = 5,
    /// <summary>On a floor or a ceiling. Turns what stands on it like a door, and what lies beside it like a hatch.</summary>
    FloorRotator = 6,
    Button = 7,
    /// <summary>Notices whoever comes near.</summary>
    Detector = 8,
    /// <summary>Notices only those who may build where it is.</summary>
    FriendDetector = 9,
    /// <summary>Notices only those who may not.</summary>
    StrangerDetector = 10,
    BeastDetector = 11,
    /// <summary>Goes on turning what is put on it, round and round against the wall: a windmill.</summary>
    WallSpinner = 12,
    /// <summary>On a floor or a ceiling. Goes on turning what stands on it or lies beside it: a revolving door.</summary>
    FloorSpinner = 13,
    /// <summary>Burns the coal that is put in it, and makes more power than anything else does.</summary>
    Burner = 14,
    /// <summary>Makes power in the wind, high up and with nothing over it.</summary>
    WindGenerator = 15,
    /// <summary>Makes power in the sun, with nothing over it but glass.</summary>
    SolarPanel = 16,
    /// <summary>Makes power in water, or beside it.</summary>
    WaterWheel = 17,
    /// <summary>Grinds the raw materials that are put in it, for as long as a windmill on its wire goes round.</summary>
    Grinder = 18,
}

public static class Parts
{
    public static bool IsTrack(this Part p) => p is Part.WallTrack or Part.GroundTrack;

    public static bool IsDetector(this Part p) => p is >= Part.Detector and <= Part.BeastDetector;

    /// <summary>Whether it turns what is put on it, a quarter round and back or for as long as it is switched on.</summary>
    public static bool IsRotator(this Part p) => p.IsOnWall() || p.IsUnderfoot();

    /// <summary>A rotator that hangs on a wall, and turns things flat against it.</summary>
    public static bool IsOnWall(this Part p) => p is Part.WallRotator or Part.WallSpinner;

    /// <summary>A rotator that goes on a floor or a ceiling, and turns things edge on.</summary>
    public static bool IsUnderfoot(this Part p) => p is Part.FloorRotator or Part.FloorSpinner;

    /// <summary>Something to press, or something that watches: what the rest of a wire does as it is told by.</summary>
    public static bool IsSwitch(this Part p) => p == Part.Button || p.IsDetector();

    /// <summary>Whether this makes power, for every wire that runs through its square or touches it.</summary>
    public static bool IsGenerator(this Part p) => p is >= Part.Burner and <= Part.WaterWheel;

    /// <summary>How much it makes while it runs. One lamp takes 1.</summary>
    public static int Power(this Part p) => p switch { Part.Burner => 12, Part.WindGenerator => 4, Part.SolarPanel => 3, Part.WaterWheel => 6, _ => 0 };

    /// <summary>Whether it is ever anything but off.</summary>
    internal static bool CanBeOn(this Part p) => p.IsSwitch() || p.IsGenerator() || p == Part.Grinder;

    /// <summary>Whether it stands on something solid, and needs no wall.</summary>
    public static bool Stands(this Part p) => p is Part.GroundTrack or Part.Grinder || p.IsGenerator();

    /// <summary>Whether a wall is enough to hold it up.</summary>
    public static bool Hangs(this Part p) => p is Part.WindGenerator or Part.WaterWheel || !(p.Stands() || p.IsUnderfoot());

    /// <summary>What this is once it is off the wall.</summary>
    public static Part Yield(this Part p) => p.IsDetector() ? Part.Detector : p;

    /// <summary>What a detector looks for next, when it is told to look for something else.</summary>
    public static Part Next(this Part detector) => detector == Part.BeastDetector ? Part.Detector : detector + 1;

    /// <summary>Whether this can be carried about, as a thing. A detector is one thing whatever it is set to look for.</summary>
    public static bool IsThing(this Part p) => p is > Part.None and <= Part.Detector or >= Part.WallSpinner and <= Part.Grinder;

    /// <summary>Whether nothing but a builder can put this up. Anyone can manage a wall.</summary>
    public static bool IsForBuilders(this Part p) => p != Part.BackWall;

    /// <summary>Seconds to take off a wall with bare hands.</summary>
    public static float DigTime(this Part p) => p switch { Part.Wire => 0.06f, Part.BackWall => 0.2f, Part.Grinder => 0.8f, _ => p.IsGenerator() ? 0.8f : 0.4f };
}

/// <summary>Everything in one square that isn't what fills it, in one byte: a wall, a part, and a wire in front.</summary>
public readonly record struct Fitting(byte Code)
{
    private const int Wired = 0x80, On = 0x40, Walled = 0x20, Kind = 0x1F;

    public bool IsNothing => Code == 0;
    public Part Part => (Part)(Code & Kind);
    public bool HasWire => (Code & Wired) != 0;
    /// <summary>Someone put a wall up here.</summary>
    public bool HasWall => (Code & Walled) != 0;
    /// <summary>A button that is pressed in, a detector that notices something, or a generator or a grinder that is running.</summary>
    public bool IsOn => (Code & On) != 0;

    public static Fitting Of(Part part, bool hasWire = false, bool hasWall = false) =>
        part is Part.Wire or Part.BackWall ? throw new ArgumentException("Wire and walls share a square with a part. They aren't one.", nameof(part)) : default(Fitting).With(part).Wire(hasWire).Wall(hasWall);

    /// <summary>With another part, which starts off whatever the last one was.</summary>
    internal Fitting With(Part part) => new((byte)((Code & (Wired | Walled)) | (int)part));
    internal Fitting Wire(bool has) => Set(Wired, has);
    internal Fitting Wall(bool has) => Set(Walled, has);
    internal Fitting Switch(bool on) => Set(On, on);

    private Fitting Set(int flag, bool on) => new((byte)(on ? Code | flag : Code & ~flag));

    /// <summary>Whether a byte from a save or a stranger is anything that could be in a square.</summary>
    internal bool IsSound => !IsNothing && Enum.IsDefined(Part) && Part is not (Part.Wire or Part.BackWall) && (!IsOn || Part.CanBeOn());
}
