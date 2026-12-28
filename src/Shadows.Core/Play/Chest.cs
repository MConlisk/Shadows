using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>
/// One chest, or two side by side that have become one with twice the room. It knows how many of each thing it has and
/// not where each pile lies, so there is nothing in it to arrange.
/// </summary>
public sealed class Chest
{
    /// <summary>Places in a single chest. Each takes one pile of one thing.</summary>
    public const int PlacesEach = 20;
    /// <summary>The most of one thing in a pile.</summary>
    public const int Pile = 100;

    private readonly Pack _holds = new();
    private int _reshaped;

    internal Chest(DimensionId id, int x, int row, bool isDouble) => (Dimension, X, Row, IsDouble) = (id, x, row, isDouble);

    public DimensionId Dimension { get; }
    /// <summary>The column it stands in, or its western half does.</summary>
    public int X { get; private set; }
    public int Row { get; private set; }
    public bool IsDouble { get; private set; }

    /// <summary>It has been dug up, so whoever still has it open doesn't.</summary>
    internal bool IsGone { get; private set; }

    /// <summary>Goes up whenever anything here does, so a server knows when there is news to send.</summary>
    internal int Changes => _holds.Changes + _reshaped;

    public IReadOnlyDictionary<Item, int> Holds => _holds.Counts;
    internal IReadOnlyList<(Item Item, int Count)> List => _holds.List;

    public int Places => IsDouble ? 2 * PlacesEach : PlacesEach;
    public int PlacesUsed => _holds.Counts.Values.Sum(PilesIn);

    /// <summary>What is in each place in use.</summary>
    public IEnumerable<(Item Item, int Count)> Piles =>
        from held in _holds.Counts
        from n in Enumerable.Range(0, PilesIn(held.Value))
        select (held.Key, Math.Min(Pile, held.Value - n * Pile));

    /// <summary>How many more of something would fit, counting what is left of its last pile.</summary>
    public int RoomFor(Item item) => (Places - PlacesUsed + PilesIn(_holds[item])) * Pile - _holds[item];

    /// <summary>Makes a chest from what a save or a host says is in it. Null if no chest could hold that.</summary>
    internal static Chest? From(DimensionId id, int x, int row, bool isDouble, IReadOnlyCollection<(Item Item, int Count)> holds)
    {
        var chest = new Chest(id, x, row, isDouble);
        // Each is checked before they are added up, so no sum can overflow.
        if (x is < 0 or >= Land.Width || row is < 0 or >= Column.Height || holds.Count > chest.Places || holds.Any(h => h.Count > chest.Places * Pile)) return null;
        chest._holds.Replace(holds);
        return chest.PlacesUsed <= chest.Places ? chest : null;
    }

    internal void Add(Item item, int count)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, RoomFor(item));
        _holds.Add(item, count);
    }

    internal bool TryTake(Item item, int count) => _holds.TryTake(item, count);

    /// <summary>It is riding on something, and that has come to rest somewhere else.</summary>
    internal void Follow(Spot to) => (X, Row) = (Land.Around(to.X), to.Row);

    internal void Widen(int west) => (X, IsDouble, _reshaped) = (west, true, _reshaped + 1);

    /// <summary>Only the half in one column is left. Returns what no longer fits.</summary>
    internal IReadOnlyList<(Item Item, int Count)> Halve(int left)
    {
        (X, IsDouble, _reshaped) = (left, false, _reshaped + 1);
        var (free, over) = (PlacesEach, new List<(Item Item, int Count)>());
        foreach (var (item, count) in _holds.Counts)
        {
            var kept = Math.Min(count, free * Pile);
            free -= PilesIn(kept);
            if (kept < count) over.Add((item, count - kept));
        }
        foreach (var (item, count) in over) _holds.TryTake(item, count);
        return over;
    }

    internal IReadOnlyList<(Item Item, int Count)> Empty()
    {
        IsGone = true;
        var all = _holds.List;
        _holds.Replace([]);
        return all;
    }

    private static int PilesIn(int count) => (count + Pile - 1) / Pile;
}

/// <summary>
/// What is in every chest. That a chest stands somewhere is a change to the land like any other, and is in the
/// <see cref="EditBook"/>. What is in it is here, and is told to nobody but whoever has it open.
/// </summary>
public sealed class ChestBook
{
    private readonly Dictionary<(DimensionId Id, int X, int Row), Chest> _chests = [];
    // One that rides on a machine goes by which block of it that is, and not by where it happens to be.
    private readonly Dictionary<(int Machine, (int Dx, int Dy) Off), Chest> _riding = [];

    /// <summary>Every chest with something in it. An empty one is no more than its squares.</summary>
    internal IEnumerable<Chest> Filled => _chests.Values.Concat(_riding.Values).Where(c => c.Holds.Count > 0);

    internal IEnumerable<((int Machine, (int Dx, int Dy) Off) Where, Chest Chest)> Riding => _riding.Select(r => (r.Key, r.Value));

    /// <summary>The chest that is one block of a machine, which is now at rest with that block in some square.</summary>
    internal Chest On(Machine machine, (int Dx, int Dy) off, Spot at)
    {
        if (!_riding.TryGetValue((machine.Number, off), out var chest)) _riding[(machine.Number, off)] = chest = new Chest(machine.Dimension, 0, 0, false);
        chest.Follow(at);
        return chest;
    }

    /// <summary>A chest has come off a machine. Returns what was in it.</summary>
    internal IReadOnlyList<(Item Item, int Count)> BreakOff(int machine, (int Dx, int Dy) off) => _riding.Remove((machine, off), out var chest) ? chest.Empty() : [];

    internal bool Restore(Chest chest, int machine, (int Dx, int Dy) off) => _riding.TryAdd((machine, off), chest);

    /// <summary>The chest standing at a square.</summary>
    /// <param name="tile">What is there, which says whether it is a chest or half of one.</param>
    internal Chest At(DimensionId id, int x, int row, Tile tile)
    {
        var west = WestOf(x, tile);
        if (!_chests.TryGetValue((id, west, row), out var chest)) _chests[(id, west, row)] = chest = new Chest(id, west, row, tile.OtherHalf() is not null);
        return chest;
    }

    /// <summary>Two chests side by side have become one. One of the two has only just been set down, so there is nothing in it.</summary>
    internal void Join(DimensionId id, int west, int row)
    {
        west = Land.Around(west);
        if (!_chests.Remove((id, west, row), out var chest) && !_chests.Remove((id, Land.Around(west + 1), row), out chest)) return;
        chest.Widen(west);
        _chests[(id, west, row)] = chest;
    }

    /// <summary>A chest is dug up, or half of a double one. Returns whatever that leaves no place for.</summary>
    internal IReadOnlyList<(Item Item, int Count)> Break(DimensionId id, int x, int row, Tile tile)
    {
        if (!_chests.Remove((id, WestOf(x, tile), row), out var chest)) return [];
        if (tile.OtherHalf() is not { } off) return chest.Empty();
        var over = chest.Halve(Land.Around(x + off));
        _chests[(id, chest.X, row)] = chest;
        return over;
    }

    internal bool Restore(Chest chest) => _chests.TryAdd((chest.Dimension, chest.X, chest.Row), chest);

    private static int WestOf(int x, Tile tile) => Land.Around(tile == Tile.ChestEast ? x - 1 : x);
}
