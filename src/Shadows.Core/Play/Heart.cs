using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>What the heart of the darkness is about.</summary>
public enum Mood : byte
{
    /// <summary>There is nobody there. It hangs over its root and mends.</summary>
    Asleep,
    /// <summary>Following whoever is nearest, too high up to be reached from the ground.</summary>
    Stalking,
    /// <summary>Lightning is about to come down where the marks are.</summary>
    Gathering,
    /// <summary>It is coming down.</summary>
    Striking,
    /// <summary>It has nothing left for a moment, and has sunk to where it can be reached.</summary>
    Spent,
    /// <summary>It has been stopped for good, and isn't anywhere.</summary>
    Gone,
}

/// <summary>The part of the darkness that can be hurt, as it is at one moment.</summary>
/// <param name="X">The middle of it. It is round.</param>
/// <param name="Health">0 to 1.</param>
/// <param name="Marks">The columns that lightning is about to come down in, or is coming down in.</param>
public sealed record Heart(double X, double Row, Mood Mood, float Health, IReadOnlyList<int> Marks)
{
    /// <summary>From its middle to its edge, in squares.</summary>
    public const double Radius = 3;
    /// <summary>The most marks there can be at once.</summary>
    public const int MostMarks = 12;
    /// <summary>How near a mark is too near, from the middle of its column.</summary>
    public const double Scorch = 1.6;
    /// <summary>Lightning starts this far over the heart, so a roof lower than that is shelter.</summary>
    private const int Over = 10;

    /// <summary>The first solid square under the sky in a marked column, which is as far down as lightning gets.</summary>
    public static int EndOf(Func<int, Column> columnAt, int mark, double row)
    {
        var (column, at) = (columnAt(mark), Math.Max(0, (int)row - Over));
        while (at < Column.Height - 1 && !column[at].IsSolid()) at++;
        return at;
    }
}
