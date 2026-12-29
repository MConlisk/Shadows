using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>Who or what hurt somebody: a person by name, a kind of beast, or a trap. If it is none of those, it was the darkness.</summary>
public sealed record Foe(string Name = "", BeastKind? Kind = null, Tile Trap = Tile.Air)
{
    /// <summary>Nothing about it is a person, and it doesn't hold back. So whoever it has just hurt gets longer to get clear.</summary>
    internal bool IsRelentless => Kind is not null || Trap != Tile.Air;
}
