using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>What someone is carrying.</summary>
public sealed class Pack
{
    private readonly SortedDictionary<Tile, int> _counts = [];

    public IReadOnlyDictionary<Tile, int> Counts => _counts;

    /// <summary>Goes up whenever anything here does, so a server knows when there is news to send.</summary>
    public int Changes { get; private set; }

    public int this[Tile tile] => _counts.GetValueOrDefault(tile);

    public void Add(Tile tile, int count = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        _counts[tile] = this[tile] + count;
        Changes++;
    }

    public bool TryTake(Tile tile)
    {
        var left = this[tile] - 1;
        if (left < 0) return false;
        if (left == 0) _counts.Remove(tile);
        else _counts[tile] = left;
        Changes++;
        return true;
    }

    internal void Replace(IEnumerable<(Tile Tile, int Count)> with)
    {
        _counts.Clear();
        foreach (var (tile, count) in with) _counts[tile] = count;
        Changes++;
    }
}
