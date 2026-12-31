using System.Collections.Immutable;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>
/// What a grinder makes of one raw material. Nothing it makes can be ground again or made back into what it came from, and
/// none of it weighs more than what went in.
/// </summary>
/// <param name="Takes">How many of it go in at a time.</param>
public sealed record Grinding(Item Raw, int Takes, Item Makes, int Count)
{
    public static ImmutableArray<Grinding> All { get; } =
    [
        new(Tile.Stone, 1, Tile.Sand, 1),
        // There is a little iron in any deep rock, for whoever has the patience.
        new(Tile.Deepstone, 4, Tile.Iron, 1),
        new(Tile.Wood, 1, Good.Fiber, 2),
        new(Tile.Crystal, 1, Good.Dust, 3),
    ];

    /// <summary>What comes of grinding something, or null if nothing does.</summary>
    public static Grinding? Of(Item raw) => All.FirstOrDefault(g => g.Raw == raw);
}
