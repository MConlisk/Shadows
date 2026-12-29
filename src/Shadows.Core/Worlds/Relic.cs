using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

/// <summary>
/// What is left of something built, once the corruption has had it more than once: no longer the thing itself, but all that
/// anybody would have to know to put it back as it was. What is to be seen of it meanwhile is one of its own echoes.
/// </summary>
/// <param name="step">How far gone it is, in clicks' worth of wear.</param>
/// <param name="squares">Everything that was part of it, rooms and all.</param>
/// <param name="fittings">What was on its walls.</param>
/// <param name="machines">What ran on them. Only a host knows of these.</param>
internal sealed class Relic(int step, IReadOnlyList<(Spot At, Tile Tile)> squares, IReadOnlyList<(Spot At, Fitting Fitting)> fittings, IReadOnlyList<Machine>? machines = null)
{
    /// <summary>The first step at which there is nothing of it left but this, and the last at which there is anything at all.</summary>
    public const int First = 2, Last = Lands.EchoReach;

    public int Step => step;
    public IReadOnlyList<(Spot At, Tile Tile)> Squares => squares;
    public IReadOnlyList<(Spot At, Fitting Fitting)> Fittings => fittings;
    public IReadOnlyList<Machine> Machines { get; internal set; } = machines ?? [];

    /// <summary>What it was like, once somebody has had to work that out.</summary>
    internal Building? Shape { get; set; }

    /// <summary>The same, a step further gone.</summary>
    public Relic Worsen() => new(step + 1, squares, fittings, Machines);

    /// <summary>A stone keeps its place whatever becomes of what was built round it, and so does a chest and all that is in it.</summary>
    public static bool Outlasts(Tile tile) => tile == Tile.ClaimStone || tile.IsChest();

    internal bool IsSound =>
        step is >= First and <= Last && squares.Any(s => Building.IsPiece(s.Tile)) && squares.All(s => !Outlasts(s.Tile) && IsSomewhere(s.At)) && fittings.All(f => !f.Fitting.IsNothing && IsSomewhere(f.At));

    private static bool IsSomewhere(Spot at) => at is { X: >= 0 and < Land.Width, Row: >= 0 and < Column.Height };
}
