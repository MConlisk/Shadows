using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

/// <summary>One player's land: every row of the columns from <paramref name="West"/> before the stone to <paramref name="East"/> after it.</summary>
public sealed record Claim(string Holder, DimensionId Dimension, int X, int Row, int West, int East)
{
    /// <summary>Everyone's and no one's: the town. Nobody may build on it, break it or take it.</summary>
    public bool IsCommon { get; init; }

    public bool Covers(int x)
    {
        var off = Land.Between(X, x);
        return off >= -West && off <= East;
    }
}

public enum ClaimOutcome
{
    Granted,
    /// <summary>Your stone is standing somewhere else. There is only ever the one.</summary>
    StoneInUse,
    /// <summary>Someone else's land is here, or too near to leave you any.</summary>
    TooClose,
    /// <summary>You are between dimensions, so there is no one place to claim.</summary>
    InShadow,
}

/// <summary>
/// Whose land is whose.
///
/// Claimed land belongs to one dimension only, and shadow can't get into it. Two rules follow from that: nobody can cross
/// from one dimension to another inside a claim (<see cref="Cuts"/>), so walls have to be faced and not walked around
/// through the dimension next door; and what others build nearby never appears in it.
///
/// A stone is either standing or in its owner's hands, and which one is decided here alone. So it can't be lost or copied,
/// and one that is destroyed is back with its owner at once, wherever they are.
/// </summary>
public sealed class ClaimBook
{
    /// <summary>Columns held on each side of a new player's stone.</summary>
    public const int FirstReach = 24;
    public const int LastReach = 256;
    /// <summary>The least land worth having on either side.</summary>
    public const int LeastReach = 8;
    /// <summary>How many times longer it takes anyone else to dig through claimed land in a hardcore world. Slow, but never impossible.</summary>
    public const float SiegeSlowness = 6;

    private readonly Dictionary<string, Claim> _byHolder = new(StringComparer.Ordinal);
    private readonly Dictionary<DimensionId, List<Claim>> _byDimension = [];
    private readonly Dictionary<string, int> _reach = new(StringComparer.Ordinal);

    public Mode Mode { get; internal set; }

    /// <summary>Raised with any claim that has begun, changed or ended.</summary>
    public event Action<Claim>? Changed;

    public IReadOnlyCollection<Claim> All => _byHolder.Values;
    public IReadOnlyDictionary<string, int> Grown => _reach;

    /// <summary>A player's standing claim, or null while they carry the stone.</summary>
    public Claim? Of(string player) => _byHolder.GetValueOrDefault(player);

    public Claim? At(DimensionId id, int x) => _byDimension.TryGetValue(id, out var claims) ? claims.Find(c => c.Covers(x)) : null;

    public int ReachOf(string player) => _reach.GetValueOrDefault(player, FirstReach);

    /// <summary>Wild land is anyone's to build on. Claimed land is its holder's.</summary>
    public bool MayBuild(string player, DimensionId id, int x) => At(id, x) is not { } claim || claim.Holder == player;

    /// <summary>In a hardcore world anyone may break into a player's land, given time. Nobody may ever dig up the town.</summary>
    public bool MayDig(string player, DimensionId id, int x) => At(id, x) is not { } claim || claim.Holder == player || (Mode == Mode.Hardcore && !claim.IsCommon);

    /// <summary>Sets land aside for good. A claim from before that stood there goes back to its owner's hands.</summary>
    internal void Reserve(Claim common)
    {
        if (_byDimension.GetValueOrDefault(common.Dimension)?.Exists(c => c.IsCommon) == true) return;
        foreach (var holder in All.Where(c => c.Dimension == common.Dimension && Overlap(c, common)).Select(c => c.Holder).ToList()) Remove(holder);
        if (!_byDimension.TryGetValue(common.Dimension, out var claims)) _byDimension[common.Dimension] = claims = [];
        claims.Add(common);
    }

    /// <summary>Everyone's name is their own to change, and their land goes with them.</summary>
    internal void Rename(string from, string to)
    {
        if (_reach.Remove(from, out var reach)) _reach[to] = reach;
        if (Of(from) is not { } claim) return;
        Remove(from);
        Put(claim with { Holder = to });
    }

    public ClaimOutcome Place(string player, DimensionId id, int x, int row)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(player);
        if (_byHolder.ContainsKey(player)) return ClaimOutcome.StoneInUse;
        if (Fit(player, id, Land.Around(x), row) is not { } claim) return ClaimOutcome.TooClose;
        Put(claim);
        return ClaimOutcome.Granted;
    }

    /// <summary>Takes a stone up, whether its owner did it or a raider. Either way the owner has it again.</summary>
    public bool Remove(string player)
    {
        if (!_byHolder.Remove(player, out var claim)) return false;
        _byDimension[claim.Dimension].Remove(claim);
        if (_byDimension[claim.Dimension].Count == 0) _byDimension.Remove(claim.Dimension);
        Changed?.Invoke(claim);
        return true;
    }

    /// <summary>A reward: more land on both sides, now and for every later claim. It stops at a neighbour's border.</summary>
    public void Grow(string player, int columns)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(player);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columns);
        _reach[player] = Math.Min(LastReach, ReachOf(player) + columns);
        if (Of(player) is not { } old) return;
        Remove(player);
        Put(Fit(player, old.Dimension, old.X, old.Row) ?? old);
    }

    /// <summary>
    /// Whether a border between two dimensions, running between two neighbouring columns, would cut a claim in half.
    /// Coming in at the edge of a claim is fine. Appearing in the middle of one is not.
    /// </summary>
    public bool Cuts(DimensionId a, int xa, DimensionId b, int xb) =>
        a != b && ((At(a, xa) is { } ca && ca.Covers(xb)) || (At(b, xb) is { } cb && cb.Covers(xa)));

    /// <summary>Puts back a claim from a save. False if it can't have been a real one.</summary>
    internal bool Restore(Claim claim)
    {
        if (string.IsNullOrWhiteSpace(claim.Holder) || _byHolder.ContainsKey(claim.Holder)) return false;
        if (claim.X is < 0 or >= Land.Width || claim.Row is < 0 or >= Column.Height) return false;
        if (claim.West is < 0 or > LastReach || claim.East is < 0 or > LastReach) return false;
        if (_byDimension.TryGetValue(claim.Dimension, out var others) && others.Exists(o => Overlap(o, claim))) return false;
        Put(claim);
        return true;
    }

    internal bool RestoreReach(string player, int reach)
    {
        if (string.IsNullOrWhiteSpace(player) || reach is < FirstReach or > LastReach) return false;
        _reach[player] = reach;
        return true;
    }

    private static bool Overlap(Claim a, Claim b) => Land.Between(a.X, b.X) is var off && off <= a.East + b.West && -off <= a.West + b.East;

    private void Put(Claim claim)
    {
        _byHolder[claim.Holder] = claim;
        if (!_byDimension.TryGetValue(claim.Dimension, out var claims)) _byDimension[claim.Dimension] = claims = [];
        claims.Add(claim);
        Changed?.Invoke(claim);
    }

    private Claim? Fit(string player, DimensionId id, int x, int row)
    {
        var (west, east) = (ReachOf(player), ReachOf(player));
        foreach (var other in _byDimension.GetValueOrDefault(id) ?? [])
        {
            if (other.Covers(x)) return null;
            var off = Land.Between(x, other.X);
            if (off > 0) east = Math.Min(east, off - other.West - 1);
            else west = Math.Min(west, -off - other.East - 1);
        }
        return west < LeastReach || east < LeastReach ? null : new Claim(player, id, x, row, west, east);
    }
}
