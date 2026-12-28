using Shadows.Core.Dimensions;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>One square, by column and row.</summary>
public readonly record struct Spot(int X, int Row);

/// <summary>A dial being held, and which way it is pushed.</summary>
public readonly record struct Turning(Dial Dial, int Way);

/// <summary>What a player wants this instant. Everything a player can do goes through here, so a server can replay it.</summary>
public readonly record struct Intent
{
    /// <summary>-1 left to 1 right.</summary>
    public float Walk { get; init; }
    public bool Run { get; init; }
    /// <summary>Jump, swim up, or climb.</summary>
    public bool Jump { get; init; }
    /// <summary>Climb down.</summary>
    public bool Down { get; init; }
    /// <summary>Null to walk within a dimension. Set to walk through shadow.</summary>
    public Turning? Turning { get; init; }
    public Spot? Dig { get; init; }
    public Spot? Place { get; init; }
    /// <summary>Swing whatever is in hand toward here.</summary>
    public Spot? Strike { get; init; }
    /// <summary>What is in hand: something to place, or something to swing.</summary>
    public Item Holding { get; init; }
}
