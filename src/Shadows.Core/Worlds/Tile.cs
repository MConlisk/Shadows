namespace Shadows.Core.Worlds;

/// <summary>What fills one square of land. Kept as a byte, so there can't be more than 256.</summary>
public enum Tile : byte
{
    Air = 0,
    Turf = 1,
    Dirt = 2,
    Sand = 3,
    Stone = 4,
    Deepstone = 5,
    Bedrock = 6,
    Coal = 7,
    Copper = 8,
    Iron = 9,
    Silver = 10,
    Gold = 11,
    Crystal = 12,
    /// <summary>What becomes of any ore once the corruption has it. Black, with green light in it, and harder than anything it was before.</summary>
    Umbrite = 13,
    Water = 14,
    Trunk = 15,
    Wood = 16,
    /// <summary>Each player's one claim. Where it stands, the land round it is theirs.</summary>
    ClaimStone = 17,
    /// <summary>Light to live by. It hangs in the open and stops nobody.</summary>
    Lamp = 18,
    Brick = 19,
    /// <summary>Brick with iron through it, for walls that have to last.</summary>
    BoundBrick = 20,
    /// <summary>Stops people and not light.</summary>
    Glass = 21,
    /// <summary>On claimed land it opens to the holder alone. Anywhere else it opens to anyone. Beasts can't work it.</summary>
    Door = 22,
    Ladder = 23,
    Snow = 24,
    Ash = 25,
    /// <summary>Red, and as good as stone for making brick.</summary>
    Clay = 26,

    // What only the land itself has any of. Nobody can carry these about, so nobody can build with them.
    /// <summary>The walls of whatever was here before anybody came. Nothing ever made any mark on it.</summary>
    OldStone = 27,
    /// <summary>What there is inside those. It is hard going, but it gives.</summary>
    OldBrick = 28,
    /// <summary>A floor that has spikes under it.</summary>
    Spikes = 29,
    /// <summary>A wall with a hole in it, and a dart in the hole.</summary>
    DartThrower = 30,
    /// <summary>A grating in a floor, with fire under it.</summary>
    FireVent = 31,
    /// <summary>A stone in a ceiling that is waiting for somebody to walk under it.</summary>
    LooseStone = 32,

    // A bench's level is part of what it is, so it can be dug up and moved without losing its upgrades.
    WorkBench1 = 33, WorkBench2, WorkBench3,
    AdvancedBench1 = 36, AdvancedBench2, AdvancedBench3, AdvancedBench4, AdvancedBench5, AdvancedBench6, AdvancedBench7, AdvancedBench8, AdvancedBench9, AdvancedBench10, AdvancedBench11, AdvancedBench12,
    WeaponBench1 = 48, WeaponBench2, WeaponBench3, WeaponBench4, WeaponBench5, WeaponBench6, WeaponBench7,
    ArmorBench1 = 55, ArmorBench2, ArmorBench3, ArmorBench4, ArmorBench5, ArmorBench6, ArmorBench7,
    BuilderBench1 = 62, BuilderBench2, BuilderBench3,

    /// <summary>Somewhere to keep things. Set beside another that stands alone, the two become the halves of one.</summary>
    Chest = 65, ChestWest, ChestEast,

    /// <summary>What a platform is made of. It has to hang on wall track, or be beside another that does.</summary>
    Platform = 68,
    /// <summary>The same for a cart, on track over the ground.</summary>
    Cart = 69,

    /// <summary>Rock that ran as fire and set again black and glassy. Hard, and it comes away in sharp-edged blocks.</summary>
    Obsidian,
    /// <summary>Rock melted by the heat far below. It glows, and it burns whoever is in it.</summary>
    Lava,
}

/// <summary>Somewhere things are made.</summary>
public enum Station : byte
{
    /// <summary>No bench at all, only what anyone can do anywhere.</summary>
    Hands,
    WorkBench,
    AdvancedBench,
    WeaponBench,
    ArmorBench,
    BuilderBench,
}

public static class Tiles
{
    public static bool IsSolid(this Tile t) => t is not (Tile.Air or Tile.Water or Tile.Lava or Tile.Trunk or Tile.Lamp or Tile.Ladder) && !t.IsFurniture();

    /// <summary>Whether light is stopped here as rock stops it.</summary>
    public static bool IsDark(this Tile t) => t.IsSolid() && t != Tile.Glass;

    /// <summary>Something you can build with.</summary>
    public static bool IsPlaceable(this Tile t) => t is Tile.Lamp or Tile.Ladder or Tile.Chest || t.IsBench() || (t.IsSolid() && t != Tile.Bedrock && !t.IsOld());

    /// <summary>Built by whoever was here before anybody came. There is no making more of it.</summary>
    public static bool IsOld(this Tile t) => t is >= Tile.OldStone and <= Tile.LooseStone;

    /// <summary>It hurts whoever isn't careful of it. A steady hand can take it apart.</summary>
    public static bool IsTrap(this Tile t) => t is >= Tile.Spikes and <= Tile.LooseStone;

    /// <summary>Something can be put here.</summary>
    public static bool IsOpen(this Tile t) => t is Tile.Air or Tile.Water;

    /// <summary>Earth, and whatever else there is in place of it. A shovel is for these.</summary>
    public static bool IsLoose(this Tile t) => t is Tile.Turf or Tile.Dirt or Tile.Sand or Tile.Snow or Tile.Ash or Tile.Clay;

    public static bool IsOre(this Tile t) => t is >= Tile.Coal and <= Tile.Umbrite;

    public static bool IsBench(this Tile t) => t is >= Tile.WorkBench1 and <= Tile.BuilderBench3;

    public static bool IsChest(this Tile t) => t is >= Tile.Chest and <= Tile.ChestEast;

    /// <summary>Which way the other half of a double chest is, or null for anything else.</summary>
    public static int? OtherHalf(this Tile t) => t switch { Tile.ChestWest => 1, Tile.ChestEast => -1, _ => null };

    /// <summary>Stands on a floor, and anyone can walk past it.</summary>
    public static bool IsFurniture(this Tile t) => t is >= Tile.WorkBench1 and <= Tile.ChestEast;

    /// <summary>Which bench this is, and how far it has been upgraded.</summary>
    public static (Station Station, int Level)? Bench(this Tile t) => t switch
    {
        >= Tile.WorkBench1 and <= Tile.WorkBench3 => (Station.WorkBench, t - Tile.WorkBench1 + 1),
        >= Tile.AdvancedBench1 and <= Tile.AdvancedBench12 => (Station.AdvancedBench, t - Tile.AdvancedBench1 + 1),
        >= Tile.WeaponBench1 and <= Tile.WeaponBench7 => (Station.WeaponBench, t - Tile.WeaponBench1 + 1),
        >= Tile.ArmorBench1 and <= Tile.ArmorBench7 => (Station.ArmorBench, t - Tile.ArmorBench1 + 1),
        >= Tile.BuilderBench1 and <= Tile.BuilderBench3 => (Station.BuilderBench, t - Tile.BuilderBench1 + 1),
        _ => null,
    };

    /// <summary>Seconds to dig out with the plainest tool that suits it, or null if it can't be done.</summary>
    public static float? DigTime(this Tile t) => t switch
    {
        _ when t.IsLoose() => 0.22f,
        Tile.Lamp or Tile.Ladder => 0.2f,
        Tile.Glass => 0.25f,
        Tile.Trunk => 0.5f,
        Tile.Wood => 0.3f,
        Tile.Stone => 0.45f,
        Tile.Coal or Tile.Copper or Tile.Door or Tile.Platform or Tile.Cart => 0.6f,
        Tile.Deepstone => 0.8f,
        Tile.Iron or Tile.Silver or Tile.Brick => 0.9f,
        Tile.Gold or Tile.Crystal => 1.2f,
        Tile.Obsidian => 2.4f,
        Tile.Chest or Tile.ChestWest or Tile.ChestEast => 1f,
        Tile.OldBrick or Tile.Umbrite => 1.4f,
        _ when t.IsTrap() => 1.6f,
        Tile.BoundBrick => 2f,
        Tile.ClaimStone => 3f,
        _ => t.IsBench() ? 0.8f : null,
    };

    /// <summary>What you are left holding.</summary>
    public static Tile Yield(this Tile t) => t switch
    {
        Tile.Turf => Tile.Dirt,
        Tile.Trunk => Tile.Wood,
        Tile.ChestWest or Tile.ChestEast => Tile.Chest,
        Tile.OldBrick => Tile.Brick,
        Tile.Spikes => Tile.Iron,
        Tile.DartThrower => Tile.Copper,
        Tile.FireVent => Tile.Coal,
        Tile.LooseStone => Tile.Stone,
        _ => t,
    };
}
