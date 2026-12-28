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
    public bool Jump { get; init; }
    /// <summary>Null to walk within a dimension. Set to walk through shadow.</summary>
    public Turning? Turning { get; init; }
    public Spot? Dig { get; init; }
    public Spot? Place { get; init; }
    /// <summary>Swing a blade toward here.</summary>
    public Spot? Strike { get; init; }
    /// <summary>What to place.</summary>
    public Tile Holding { get; init; }
}
