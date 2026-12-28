namespace Shadows.Core.Play;

/// <summary>What someone is carrying.</summary>
public sealed class Pack
{
    private readonly SortedDictionary<Item, int> _counts = [];

    public IReadOnlyDictionary<Item, int> Counts => _counts;

    /// <summary>All of it as it is now, to be kept or sent.</summary>
    public IReadOnlyList<(Item Item, int Count)> List => [.. _counts.Select(c => (c.Key, c.Value))];

    /// <summary>Goes up whenever anything here does, so a server knows when there is news to send.</summary>
    public int Changes { get; private set; }

    public int this[Item item] => _counts.GetValueOrDefault(item);

    /// <summary>The best of one kind of gear in here, if there is any.</summary>
    public Grade? Best(Gear gear)
    {
        for (var grade = Grade.EnhancedCrystal; ; grade--)
        {
            if (_counts.ContainsKey(new Item(gear, grade))) return grade;
            if (grade == Grade.Wood) return null;
        }
    }

    public void Add(Item item, int count = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        _counts[item] = this[item] + count;
        Changes++;
    }

    public bool TryTake(Item item, int count = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        var left = this[item] - count;
        if (left < 0) return false;
        if (left == 0) _counts.Remove(item);
        else _counts[item] = left;
        Changes++;
        return true;
    }

    public bool Holds(IEnumerable<(Item Item, int Count)> all) => all.All(n => this[n.Item] >= n.Count);

    /// <summary>Takes all of it, or none.</summary>
    public bool TryTake(IReadOnlyCollection<(Item Item, int Count)> all)
    {
        if (!Holds(all)) return false;
        foreach (var (item, count) in all) TryTake(item, count);
        return true;
    }

    internal void Replace(IEnumerable<(Item Item, int Count)> with)
    {
        _counts.Clear();
        foreach (var (item, count) in with) _counts[item] = count;
        Changes++;
    }
}
