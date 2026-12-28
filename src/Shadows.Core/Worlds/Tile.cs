namespace Shadows.Core.Worlds;

/// <summary>What fills one square of land. Stored as a byte in saves: add new ones at the end, never renumber.</summary>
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
    Water = 13,
    Trunk = 14,
    Wood = 15,
    /// <summary>Each player's one claim. Where it stands, the land round it is theirs.</summary>
    ClaimStone = 16,
    /// <summary>Light to live by. It hangs in the open and stops nobody.</summary>
    Lamp = 17,
}

public static class Tiles
{
    public static bool IsSolid(this Tile t) => t is not (Tile.Air or Tile.Water or Tile.Trunk or Tile.Lamp);

    /// <summary>Something you can build with.</summary>
    public static bool IsPlaceable(this Tile t) => t == Tile.Lamp || (t.IsSolid() && t != Tile.Bedrock);

    /// <summary>Something can be put here.</summary>
    public static bool IsOpen(this Tile t) => t is Tile.Air or Tile.Water;

    public static bool IsOre(this Tile t) => t is >= Tile.Coal and <= Tile.Crystal;

    /// <summary>Seconds to dig out by hand, or null if it can't be done.</summary>
    public static float? DigTime(this Tile t) => t switch
    {
        Tile.Turf or Tile.Dirt or Tile.Sand or Tile.Lamp => 0.22f,
        Tile.Trunk => 0.5f,
        Tile.Wood => 0.3f,
        Tile.Stone => 0.45f,
        Tile.Coal or Tile.Copper => 0.6f,
        Tile.Deepstone => 0.8f,
        Tile.Iron or Tile.Silver => 0.9f,
        Tile.Gold or Tile.Crystal => 1.2f,
        Tile.ClaimStone => 3f,
        _ => null,
    };

    /// <summary>What you are left holding.</summary>
    public static Tile Yield(this Tile t) => t switch
    {
        Tile.Turf => Tile.Dirt,
        Tile.Trunk => Tile.Wood,
        _ => t,
    };
}
