using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>
/// Which boards on top of a house are its roof, and how that slopes. A roof is built in steps and drawn as a slope: the line
/// goes through the middle of every step, and on from there to the ridge and the eaves.
/// </summary>
internal readonly struct Roofs(Func<int, Column> columnAt)
{
    /// <summary>The boards a roof may be thick, the squares one step of it may be wide to either side, and how far up or down the next may be.</summary>
    private const int Thick = 3, Wide = 12, High = 3;

    /// <summary>Some columns side by side where the top of the roof is as high.</summary>
    private readonly record struct Step(int From, int To, int Row)
    {
        public float Middle => (From + To + 1) / 2f;
    }

    /// <summary>How a roof goes in one column of it.</summary>
    /// <param name="Middle">Where the step that the column is part of has its middle.</param>
    /// <param name="Top">The row that the line goes through there.</param>
    /// <param name="ToWest">How much it falls for each square further east, west of the middle.</param>
    /// <param name="ToEast">The same, east of it.</param>
    public readonly record struct Slope(float Middle, float Top, float ToWest, float ToEast);

    /// <summary>Boards that were part of a house from the first, with the sky over them.</summary>
    public static bool Has(Column column, int row)
    {
        for (var up = 0; up < Thick; up++)
        {
            if (column[row - up] != Tile.Wood || !column.IsNatural(row - up) || column.IsWorn(row - up)) return false;
            if (IsOutside(column, row - up - 1) && column[row - up - 1] is Tile.Air or Tile.Lamp) return true;
        }
        return false;
    }

    /// <summary>There is only the sky behind it.</summary>
    public static bool IsOutside(Column column, int row) => row < column.Surface && !column.IsIndoors(row) && !column.FittingAt(row).HasWall;

    /// <summary>How the roof goes in a column, or null where what is up there is a floor with something to hide behind along the edge.</summary>
    /// <param name="top">The highest row of it there.</param>
    public Slope? At(int x, int top)
    {
        var here = StepAt(x, top);
        var (west, east) = (Next(here, -1), Next(here, 1));
        if (IsRampart(here) || west is { } w && IsRampart(w) || east is { } e && IsRampart(e)) return null;
        if (!IsRidge(here)) return new(here.Middle, here.Row, Fall(here, -1), Fall(here, 1));
        var toWest = Fall(west!.Value, -1);
        return new(here.Middle, west.Value.Row + toWest * (here.Middle - west.Value.Middle), toWest, Fall(east!.Value, 1));
    }

    private int? TopAt(int x, int near)
    {
        var column = columnAt(x);
        for (var row = near - High; row <= near + High; row++) if (Has(column, row)) return row;
        return null;
    }

    private Step StepAt(int x, int row)
    {
        var (from, to) = (x, x);
        while (from > x - Wide && TopAt(from - 1, row) == row) from--;
        while (to < x + Wide && TopAt(to + 1, row) == row) to++;
        return new(from, to, row);
    }

    private Step? Next(Step step, int way)
    {
        var beside = way < 0 ? step.From - 1 : step.To + 1;
        return TopAt(beside, step.Row) is { } row ? StepAt(beside, row) : null;
    }

    private bool IsRidge(Step step) => Next(step, -1) is { } a && Next(step, 1) is { } b && a.Row > step.Row && b.Row > step.Row;

    /// <summary>Whether it is the end of a row and stands up over the rest. The end of a roof is the lowest of it.</summary>
    private bool IsRampart(Step step)
    {
        var (west, east) = (Next(step, -1), Next(step, 1));
        return west is null != east is null && (west ?? east)!.Value.Row > step.Row;
    }

    /// <summary>Along to the next step on that side. Where there is none, or that is the ridge, it goes on as it does on the other.</summary>
    private float Fall(Step step, int way) => Along(step, way) ?? Along(step, -way) ?? 0;

    private float? Along(Step step, int way) => Next(step, way) is { } next && !IsRidge(next) ? (next.Row - step.Row) / (next.Middle - step.Middle) : null;
}
