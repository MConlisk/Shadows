using Shadows.Core.Dimensions;

namespace Shadows.Core.Worlds;

public enum ClaimOutcome
{
    Granted,
    AlreadyYours,
    HeldByAnother,
    /// <summary>You hold a different dimension. Give that one up first; it is never lost by accident.</summary>
    HomeElsewhere,
}

/// <summary>Who holds which dimension. First come, first served, one each.</summary>
public sealed class ClaimBook
{
    private readonly Dictionary<DimensionId, string> _holders = [];
    private readonly Dictionary<string, DimensionId> _homes = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<DimensionId, string> Holders => _holders;

    public string? HolderOf(DimensionId id) => _holders.GetValueOrDefault(id);

    public DimensionId? HomeOf(string player) => _homes.TryGetValue(player, out var id) ? id : null;

    /// <summary>Wild land is anyone's to dig and build on. Claimed land is its holder's alone.</summary>
    public bool MayChange(string player, DimensionId id) => HolderOf(id) is not { } holder || holder == player;

    public ClaimOutcome Claim(string player, DimensionId id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(player);
        if (_holders.TryGetValue(id, out var holder)) return holder == player ? ClaimOutcome.AlreadyYours : ClaimOutcome.HeldByAnother;
        if (_homes.ContainsKey(player)) return ClaimOutcome.HomeElsewhere;
        _holders[id] = player;
        _homes[player] = id;
        return ClaimOutcome.Granted;
    }

    public bool Release(string player) => _homes.Remove(player, out var id) && _holders.Remove(id);
}
