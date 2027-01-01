using Shadows.Core.Dimensions;

namespace Shadows.Core.Worlds;

/// <summary>Where a block would go if it were put on a machine, or what it would be the first block of.</summary>
internal readonly record struct Joint(Machine? To, MachineKind Kind, Spot At, bool IsUpright, (int Dx, int Dy) Off);

/// <summary>Every machine there is. Only <see cref="Lands"/> changes it, since what rests on the land is part of what is there.</summary>
public sealed class MachineBook
{
    private readonly Dictionary<int, Machine> _all = [];
    private readonly Dictionary<DimensionId, List<Machine>> _byDimension = [];
    private int _last;

    public IReadOnlyCollection<Machine> All => _all.Values;

    public IReadOnlyList<Machine> In(DimensionId id) => _byDimension.TryGetValue(id, out var here) ? here : [];

    public Machine? this[int number] => _all.GetValueOrDefault(number);

    internal int NextNumber => ++_last;

    internal void Add(Machine machine)
    {
        _last = Math.Max(_last, machine.Number);
        _all.Add(machine.Number, machine);
        if (!_byDimension.TryGetValue(machine.Dimension, out var here)) _byDimension[machine.Dimension] = here = [];
        here.Add(machine);
    }

    internal Machine? Remove(int number)
    {
        if (!_all.Remove(number, out var machine)) return null;
        var here = _byDimension[machine.Dimension];
        if (here.Remove(machine) && here.Count == 0) _byDimension.Remove(machine.Dimension);
        return machine;
    }
}
