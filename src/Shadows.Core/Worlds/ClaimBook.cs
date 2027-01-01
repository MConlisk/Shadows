using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

public enum ClaimOutcome
{
    Granted,
    /// <summary>Your stone is standing somewhere else. There is only ever the one.</summary>
    StoneInUse,
    /// <summary>Someone else's land is here, or too near to leave you any.</summary>
    TooClose,
    /// <summary>You are between dimensions, so there is no one place to claim.</summary>
    InShadow,
    /// <summary>This is your team's land already. A stone adds to it only when it is set beside one that is there.</summary>
    Apart,
    /// <summary>Your team's stronghold here is as wide as one can be.</summary>
    Widest,
    /// <summary>Too much of what is here is corrupted, and there is no claiming it until it isn't.</summary>
    Blighted,
    /// <summary>This is a ruin, or too near one. Whoever built it still has it, in a way.</summary>
    Ruined,
    /// <summary>Bandits have this land, or some too near it, and will for as long as their chief lives.</summary>
    Lawless,
}

/// <summary>
/// Whose land is whose.
///
/// Claimed land belongs to one dimension only, and shadow can't get into it. Two rules follow from that: nobody can cross
/// from one dimension to another inside a stronghold (<see cref="Cuts"/>), so walls have to be faced and not walked around
/// through the dimension next door; and what others build nearby never appears in it.
///
/// A stone is either standing or in its owner's hands, and which one is decided here alone. So it can't be lost or copied,
/// and one that is destroyed is back with its owner at once, wherever they are.
///
/// Teammates make one stronghold of their stones by setting them side by side. A stone to the east of the others adds all
/// its land on the east, one to the west adds it on the west, and one above, below or between them adds to both sides, so
/// a team chooses which way it grows. What each stone adds is settled when it is set down and only its owner's
/// quests change it, so whatever becomes of the other stones it is still there.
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

    private readonly Dictionary<string, Stronghold> _byHolder = new(StringComparer.Ordinal);
    private readonly Dictionary<DimensionId, List<Stronghold>> _byDimension = [];
    private readonly Dictionary<string, int> _reach = new(StringComparer.Ordinal);

    public Mode Mode { get; internal set; }
    public TeamBook Teams { get; } = new();

    /// <summary>Everything that stood before anybody came. Nobody can claim any of it, but for a hold that has fallen.</summary>
    internal SiteBook? Sites { get; set; }

    /// <summary>Raised with a claim that has begun, changed or ended, and all the land that may be different for it.</summary>
    public event Action<Claim, Stronghold>? Changed;

    /// <summary>Every stone that is standing.</summary>
    public IEnumerable<Claim> All => _byHolder.Select(h => h.Value.Of(h.Key)!);
    public IEnumerable<Stronghold> Strongholds => _byHolder.Values.Distinct();
    public IReadOnlyDictionary<string, int> Grown => _reach;

    /// <summary>A player's standing claim, or null while they carry the stone.</summary>
    public Claim? Of(string player) => StrongholdOf(player)?.Of(player);

    /// <summary>All the land a player's stone is a part of.</summary>
    public Stronghold? StrongholdOf(string player) => _byHolder.GetValueOrDefault(player);

    /// <summary>Where someone lives: at their own stone, or while they carry it, at the first there is of their team's.</summary>
    public Claim? HomeOf(string player) => Of(player) ?? Teams.Of(player).Select(Of).FirstOrDefault(c => c is not null);

    public Stronghold? At(DimensionId id, int x) => _byDimension.TryGetValue(id, out var lands) ? lands.Find(l => l.Covers(x)) : null;

    public int ReachOf(string player) => _reach.GetValueOrDefault(player, FirstReach);

    /// <summary>Whether land is a player's own, or their team's.</summary>
    public bool IsTheirs(string player, Stronghold land)
    {
        foreach (var claim in land.Claims) if (!claim.IsCommon && Teams.AreTogether(claim.Holder, player)) return true;
        return false;
    }

    /// <summary>Wild land is anyone's to build on. Claimed land is its holders' and their team's.</summary>
    public bool MayBuild(string player, DimensionId id, int x) => At(id, x) is not { } land || IsTheirs(player, land);

    /// <summary>In a hardcore world anyone may break into a player's land, given time. Nobody may ever dig up the town.</summary>
    public bool MayDig(string player, DimensionId id, int x) => At(id, x) is not { } land || IsTheirs(player, land) || (Mode == Mode.Hardcore && !land.IsCommon);

    /// <summary>Sets land aside for good. A claim from before that stood there goes back to its owner's hands.</summary>
    internal void Reserve(Claim common)
    {
        if (_byDimension.GetValueOrDefault(common.Dimension)?.Exists(l => l.IsCommon) == true) return;
        var land = new Stronghold([common]);
        foreach (var holder in Strongholds.Where(land.Overlaps).SelectMany(l => l.Claims).Select(c => c.Holder).ToList()) Remove(holder);
        Hold(land);
    }

    /// <summary>Everyone's name is their own to change, and their land and team go with them.</summary>
    internal void Rename(string from, string to)
    {
        if (_reach.Remove(from, out var reach)) _reach[to] = reach;
        Teams.Rename(from, to);
        if (StrongholdOf(from) is not { } old || old.Of(from) is not { } claim) return;
        LetGo(old);
        var land = old.Change(from, c => c with { Holder = to });
        Hold(land);
        Changed?.Invoke(claim, old);
        Changed?.Invoke(land.Of(to)!, land);
    }

    public ClaimOutcome Place(string player, DimensionId id, int x, int row)
    {
        var (outcome, land) = Foresee(player, id, x, row);
        if (land is null) return outcome;
        if (land.Claims.Count > 1) LetGo(StrongholdOf(land.Claims[0].Holder)!);
        Hold(land);
        Changed?.Invoke(land.Of(player)!, land);
        return outcome;
    }

    /// <summary>What would come of setting a stone down somewhere, and if it would be granted, all the land it would be a part of.</summary>
    public (ClaimOutcome Outcome, Stronghold? Land) Foresee(string player, DimensionId id, int x, int row)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(player);
        if (_byHolder.ContainsKey(player)) return (ClaimOutcome.StoneInUse, null);
        if (Sites?.Bars(id, x, row) is { } site) return (Barred(site), null);
        var stone = new Claim(player, id, Land.Around(x), row, 0, 0);
        var here = At(id, x);
        var beside = _byDimension.GetValueOrDefault(id)?.Find(l => IsTheirs(player, l) && l.HasPlaceAt(x, row));
        var isWild = here is null && beside is null;
        if (here is not null && here != beside) return (IsTheirs(player, here) ? ClaimOutcome.Apart : ClaimOutcome.TooClose, null);
        if (Share(stone, beside) is not var (west, east)) return (beside is not null && RoomAround(beside).InAll <= LeastReach ? ClaimOutcome.Widest : isWild && Hemming(id, x, row) is { } near ? Barred(near) : ClaimOutcome.TooClose, null);
        stone = stone with { West = west, East = east };
        return (ClaimOutcome.Granted, beside?.With(stone) ?? new Stronghold([stone]));
    }

    /// <summary>
    /// Takes a stone up, whether its owner did it or a raider. Either way the owner has it again. Only the land it added
    /// goes with it: any other stones it stood with still hold all of theirs.
    /// </summary>
    public bool Remove(string player)
    {
        if (StrongholdOf(player) is not { } land) return false;
        LetGo(land);
        if (land.Without(player) is { } left) Hold(left);
        Changed?.Invoke(land.Of(player)!, land);
        return true;
    }

    /// <summary>A reward: more land, now and for every later claim, as much as on both sides of a stone that stands alone. It stops at a neighbour's border.</summary>
    public void Grow(string player, int columns)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(player);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columns);
        _reach[player] = Math.Min(LastReach, ReachOf(player) + columns);
        if (StrongholdOf(player) is not { } old) return;
        var (claim, room) = (old.Of(player)!, RoomAround(old));
        // A stone that adds to one side goes on adding to that side.
        var (west, east) = Split(ReachOf(player), claim.West == 0 ? 0 : claim.West + room.West, claim.East == 0 ? 0 : claim.East + room.East, claim.West + claim.East + room.InAll);
        if (west <= claim.West && east <= claim.East) return;
        LetGo(old);
        var land = old.Change(player, c => c with { West = Math.Max(west, c.West), East = Math.Max(east, c.East) });
        Hold(land);
        Changed?.Invoke(land.Of(player)!, land);
    }

    /// <summary>
    /// Whether a border between two dimensions, running between two neighbouring columns, would cut a stronghold or a ruin
    /// in half. Coming in at the edge of one is fine. Appearing in the middle of one is not.
    /// </summary>
    public bool Cuts(DimensionId a, int xa, DimensionId b, int xb) => a != b && (AreOne(a, xa, xb) || AreOne(b, xb, xa));

    private bool AreOne(DimensionId id, int x, int beside) => At(id, x)?.Covers(beside) == true || Sites?.At(id, x)?.Covers(beside) == true;

    private static ClaimOutcome Barred(Site site) => site.IsHold ? ClaimOutcome.Lawless : ClaimOutcome.Ruined;

    /// <summary>A ruin or a hold that is too near for there to be room for a stone.</summary>
    private Site? Hemming(DimensionId id, int x, int row) => Sites?.In(id).FirstOrDefault(s => s.IsNear(x, row, LeastReach) && !Sites.HasFallen(s));

    /// <summary>Puts back a stronghold from a save, or from a host. False if any of it is somebody's already.</summary>
    internal bool Restore(Stronghold land)
    {
        if (land.Claims.Any(c => _byHolder.ContainsKey(c.Holder)) || _byDimension.GetValueOrDefault(land.Dimension)?.Exists(land.Overlaps) == true) return false;
        Hold(land);
        Changed?.Invoke(land.Claims[0], land);
        return true;
    }

    internal bool RestoreReach(string player, int reach)
    {
        if (string.IsNullOrWhiteSpace(player) || reach is < FirstReach or > LastReach) return false;
        _reach[player] = reach;
        return true;
    }

    private void Hold(Stronghold land)
    {
        if (!land.IsCommon) foreach (var claim in land.Claims) _byHolder[claim.Holder] = land;
        if (!_byDimension.TryGetValue(land.Dimension, out var lands)) _byDimension[land.Dimension] = lands = [];
        lands.Add(land);
    }

    private void LetGo(Stronghold land)
    {
        foreach (var claim in land.Claims) _byHolder.Remove(claim.Holder);
        if (_byDimension[land.Dimension].Remove(land) && _byDimension[land.Dimension].Count == 0) _byDimension.Remove(land.Dimension);
    }

    /// <summary>What a stone would add on each side, or null if there is too little room for it to be worth setting down.</summary>
    private (int West, int East)? Share(Claim stone, Stronghold? beside)
    {
        var reach = ReachOf(stone.Holder);
        if (beside is null)
        {
            var alone = RoomAround(new Stronghold([stone]));
            var (west, east) = (Math.Min(reach, alone.West), Math.Min(reach, alone.East));
            return west < LeastReach || east < LeastReach ? null : (west, east);
        }
        // On the outside of the others the stone takes up a column more itself, and all it adds is on that side.
        var (room, side) = (RoomAround(beside), beside.Beside(stone.X));
        var taken = side == 0 ? 0 : 1;
        var share = Split(reach, side > 0 ? 0 : room.West - taken, side < 0 ? 0 : room.East - taken, room.InAll - taken);
        return share.West + share.East < LeastReach ? null : share;
    }

    /// <summary>
    /// Shares out what a stone holds: as much on each side, or twice as much on one where nothing can go on the other.
    /// Whatever there is no room for is lost.
    /// </summary>
    private static (int West, int East) Split(int reach, int west, int east, int inAll)
    {
        (west, east) = west <= 0 ? (0, Math.Min(2 * reach, east)) : east <= 0 ? (Math.Min(2 * reach, west), 0) : (Math.Min(reach, west), Math.Min(reach, east));
        west = Math.Clamp(west, 0, Math.Max(0, inAll));
        return (west, Math.Clamp(east, 0, Math.Max(0, inAll) - west));
    }

    /// <summary>Wild columns between a stronghold and its neighbours, and how many more it could have before it is as wide as one can be.</summary>
    private (int West, int East, int InAll) RoomAround(Stronghold land)
    {
        var (west, east) = (Land.Width, Land.Width);
        foreach (var other in _byDimension.GetValueOrDefault(land.Dimension) ?? []) if (other != land) Near(other.First, other.Wide);
        foreach (var site in Sites?.In(land.Dimension) ?? [])
            if (!Sites!.HasFallen(site) && (!site.IsUnder || land.Claims.Any(c => site.IsAtDepth(c.Row)))) Near(site.First, site.Wide);
        return (west, east, Stronghold.MostWide - land.Wide);

        void Near(int first, int wide)
        {
            west = Math.Min(west, Land.Around(land.First - first - wide));
            east = Math.Min(east, Land.Around(first - land.First - land.Wide));
        }
    }
}
