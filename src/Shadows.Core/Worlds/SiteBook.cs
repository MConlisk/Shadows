using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

/// <summary>
/// Every ruin and every hold there is, and what has become of them since. Where they are and how they are built is part of the land.
/// What is kept here is only what people have done to them: which chests have been found, which mines are running again,
/// which bandits are dead, which of the dead are dead again, and which holds have fallen.
/// </summary>
public sealed class SiteBook
{
    private readonly Sites _sites;
    private readonly HashSet<(DimensionId Id, int First)> _fallen = [], _running = [];
    private readonly Dictionary<(DimensionId Id, int First), ulong> _slain = [];
    private readonly HashSet<(DimensionId Id, Spot At)> _found = [];

    internal SiteBook(Land land) => _sites = new Sites(land);

    /// <summary>Raised when a hold has fallen.</summary>
    internal event Action<Site>? Fell;

    /// <summary>Every one there is in a dimension.</summary>
    public IReadOnlyList<Site> In(DimensionId id) => _sites.In(id);

    /// <summary>The one that a column is part of.</summary>
    public Site? At(DimensionId id, int x) => _sites.At(id, x);

    /// <summary>The one that a square is inside of, if it is in any.</summary>
    public Site? Around(DimensionId id, Spot at) => _sites.At(id, at.X) is { } site && site.IsInside(at) ? site : null;

    /// <summary>Whether the chief of a hold is dead. Nobody goes raiding from there any more, and its land is anyone's to claim.</summary>
    public bool HasFallen(Site site) => _fallen.Contains(site.Key);

    /// <summary>Whether there are bandits in a hold who would come and raid somebody.</summary>
    public bool Stands(Site site) => site.IsHold && !HasFallen(site);

    /// <summary>What keeps anyone from claiming a column at a row, if there is such a thing.</summary>
    internal Site? Bars(DimensionId id, int x, int row) => At(id, x) is { } site && site.IsAtDepth(row) && !HasFallen(site) ? site : null;

    /// <summary>The holds nobody has beaten yet that are no more than a click away from somewhere. The nearest is first.</summary>
    public IEnumerable<Site> HoldsBeside(DimensionId id) => Sites.Beside(id).SelectMany(In).Where(Stands);

    /// <summary>
    /// A hold that is two or three clicks from somewhere, that nobody has beaten, and that is to somebody's liking. Null if there is none.
    /// </summary>
    /// <param name="mayBe">Whether there is any use in looking somewhere. It has to be quick to tell: there are a great many places to look.</param>
    /// <param name="roll">With another of these it may be another one.</param>
    internal Site? HoldFurtherFrom(DimensionId id, Func<DimensionId, bool> mayBe, Func<Site, bool> isWanted, int roll)
    {
        foreach (var there in Sites.FurtherFrom(id, roll)) if (mayBe(there) && _sites.HoldIn(there) is { } hold && Stands(hold) && isWanted(hold)) return hold;
        return null;
    }

    /// <inheritdoc cref="Sites.Somewhere"/>
    public Site? Somewhere(DimensionId from, int nearest, int furthest, Func<Site, bool> isWanted, int what) => _sites.Somewhere(from, nearest, furthest, isWanted, what);

    internal IReadOnlyCollection<(DimensionId Id, int First)> Fallen => _fallen;
    internal IReadOnlyCollection<(DimensionId Id, int First)> Running => _running;
    internal IReadOnlyDictionary<(DimensionId Id, int First), ulong> Slain => _slain;
    internal IReadOnlyCollection<(DimensionId Id, Spot At)> Found => _found;

    /// <summary>Has a hold fall. False if it had already, or there is none there.</summary>
    internal bool Fall((DimensionId Id, int First) key)
    {
        if (_sites.Of(key) is not { IsHold: true } hold || !_fallen.Add(key)) return false;
        _slain.Remove(key);
        Fell?.Invoke(hold);
        return true;
    }

    /// <summary>Whether whoever stood at one of the posts of a hold is dead, or in a ruin, dead for good this time.</summary>
    internal bool IsSlain(Site site, int post) => (_slain.GetValueOrDefault(site.Key) & 1UL << post) != 0;

    internal bool Slay((DimensionId Id, int First) key, ulong posts)
    {
        if (_sites.Of(key) is not { } site || HasFallen(site) || posts == 0 || (site.Posts.Count is < 64 and var n && posts >> n != 0)) return false;
        _slain[key] = _slain.GetValueOrDefault(key) | posts;
        return true;
    }

    /// <summary>Sets the cart going in a mine. False if it has been already, or that is no mine.</summary>
    internal bool Start((DimensionId Id, int First) key) => _sites.Of(key) is { Kind: SiteKind.Mine } && _running.Add(key);

    /// <summary>How much is in a chest that has been there all along and nobody has opened yet, or null if there is none.</summary>
    internal int? Unfound(DimensionId id, Spot at) => At(id, at.X) is { } site && !_found.Contains((id, at)) ? WorthOf(site, at) : null;

    /// <summary>What was built in a square before anybody came, whatever is there now. Null if nothing was.</summary>
    internal Tile? TileAt(DimensionId id, Spot at) => At(id, at.X)?[at];

    /// <summary>Whether a chest that nobody put there is part of the land in a square.</summary>
    internal bool HasChest(DimensionId id, Spot at) => At(id, at.X) is { } site && WorthOf(site, at) is not null;

    /// <summary>Marks a chest as opened. What was in it is there no more than once.</summary>
    internal bool Find(DimensionId id, Spot at) => HasChest(id, at) && _found.Add((id, at));

    private static int? WorthOf(Site site, Spot at)
    {
        foreach (var chest in site.Chests) if (chest.At == at) return chest.Worth;
        return null;
    }
}
