using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>What someone is carrying.</summary>
public sealed class Pack
{
    private readonly SortedDictionary<Tile, int> _counts = [];

    public IReadOnlyDictionary<Tile, int> Counts => _counts;

    public int this[Tile tile] => _counts.GetValueOrDefault(tile);

    public void Add(Tile tile, int count = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        _counts[tile] = this[tile] + count;
    }

    public bool TryTake(Tile tile)
    {
        var left = this[tile] - 1;
        if (left < 0) return false;
        if (left == 0) _counts.Remove(tile);
        else _counts[tile] = left;
        return true;
    }
}
