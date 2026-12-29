using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>A picture of a place that whoever has it can step into, however far off in shadow the place is.</summary>
/// <param name="X">The column they stood in when it was taken, and the row under their feet.</param>
public sealed record Snapshot(DimensionId Dimension, int X, int Row)
{
    public bool IsSound => X is >= 0 and < Land.Width && Row is > 0 and <= Column.Height;
}

/// <summary>
/// The snapshots one player has. The first is of the town: everyone starts with it, and nobody can lose it. Without any,
/// the only way anywhere is on foot, one dial at a time.
/// </summary>
public sealed class Album
{
    /// <summary>As many as anyone can have, the one of the town too.</summary>
    public const int Most = 12;

    private readonly List<Snapshot> _all;

    internal Album(Town town) => _all = [new Snapshot(Town.Dimension, town.Middle, town.Level)];

    public IReadOnlyList<Snapshot> All => _all;
    /// <summary>Every one that they took themselves.</summary>
    public IReadOnlyList<Snapshot> Taken => _all[1..];
    public bool IsFull => _all.Count >= Most;

    /// <summary>Goes up whenever anything here changes, so a server knows when there is news to send.</summary>
    public int Changes { get; private set; }

    internal bool TryAdd(Snapshot snapshot)
    {
        if (IsFull) return false;
        _all.Add(snapshot);
        Changes++;
        return true;
    }

    internal bool TryDiscard(int which)
    {
        if (which <= 0 || which >= _all.Count) return false;
        _all.RemoveAt(which);
        Changes++;
        return true;
    }

    /// <summary>Puts back what a save or a server says they had taken. False if it can't be true.</summary>
    internal bool Restore(IReadOnlyList<Snapshot> taken)
    {
        if (taken.Count >= Most || taken.Any(s => !s.IsSound)) return false;
        _all.RemoveRange(1, _all.Count - 1);
        _all.AddRange(taken);
        Changes++;
        return true;
    }
}
