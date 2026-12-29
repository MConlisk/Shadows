using Shadows.Core.Dimensions;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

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
    /// <summary>The dial to walk through shadow with, one at a time, or null to walk within a dimension. Which way it goes is up to which way they walk.</summary>
    public Dial? Turning { get; init; }
    /// <summary>The card to hold up, by its place in the deck, or null for none. The hand that holds it does nothing else.</summary>
    public int? Card { get; init; }
    public Spot? Dig { get; init; }
    public Spot? Place { get; init; }
    /// <summary>Swing whatever is in hand toward here.</summary>
    public Spot? Strike { get; init; }
    /// <summary>What is in hand: something to place, or something to swing.</summary>
    public Item Holding { get; init; }
}
