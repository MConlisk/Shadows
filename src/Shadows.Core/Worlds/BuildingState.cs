using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

/// <summary>What a building was made of and where, so it can show in other dimensions and come back as it was.</summary>
public sealed class BuildingShape(IReadOnlyList<(Spot At, Tile Tile)> squares, IReadOnlyList<(Spot At, Fitting Fitting)> fittings, IReadOnlyList<Machine>? machines = null)
{
    public IReadOnlyList<(Spot At, Tile Tile)> Squares { get; } = squares;
    public IReadOnlyList<(Spot At, Fitting Fitting)> Fittings { get; } = fittings;
    public IReadOnlyList<Machine> Machines { get; internal set; } = machines ?? [];

    /// <summary>A stone keeps its place whatever becomes of what was built round it, and so does a chest and all that is in it.</summary>
    public static bool Outlasts(Tile tile) => tile == Tile.ClaimStone || tile.IsChest();

    internal bool IsSound =>
        Squares.Any(s => Building.IsPiece(s.Tile))
        && Squares.All(s => Enum.IsDefined(s.Tile) && !Outlasts(s.Tile) && IsSomewhere(s.At))
        && Fittings.All(f => !f.Fitting.IsNothing && f.Fitting.IsSound && IsSomewhere(f.At));

    private static bool IsSomewhere(Spot at) => at is { X: >= 0 and < Land.Width, Row: >= 0 and < Column.Height };
}

/// <summary>
/// One building's state: what it was built as, how far it has worn down, and how long nobody has come back to it.
/// Its home shows it at <see cref="Decay"/> and another dimension shows it at <see cref="Decay"/> plus how many clicks away it is.
/// </summary>
internal sealed class BuildingState(BuildingShape shape, int decay, int stale = 0)
{
    /// <summary>The first step at which a building is worn, and the last at which there is anything left of it.</summary>
    public const int First = 1, Last = Lands.EchoReach;

    public BuildingShape Shape { get; internal set; } = shape;
    public int Decay { get; internal set; } = decay;
    public int Stale { get; internal set; } = stale;

    /// <summary>A player has come to it since the last cycle began.</summary>
    internal bool Visited { get; set; }

    /// <summary>What it was like, once somebody has had to work that out.</summary>
    internal Building? Geometry { get; set; }

    internal bool IsSound => Decay is >= First and <= Last && Stale >= 0 && Stale <= Decay && Shape.IsSound;
}
