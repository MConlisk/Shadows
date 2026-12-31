using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

/// <summary>One player's claim stone, and how many columns of land it adds on the west and on the east of wherever it stands.</summary>
public sealed record Claim(string Holder, DimensionId Dimension, int X, int Row, int West, int East)
{
    /// <summary>Everyone's and no one's: the town. Nobody may build on it, break it or take it.</summary>
    public bool IsCommon { get; init; }
}

/// <summary>
/// Land held in one piece: every row of its columns. One claim stone holds it, or several that a team has set together.
///
/// How big it is comes from the stones and nothing else. It is the columns they stand in, and out from there on each side
/// all that they add to that side. So a stone that is lost takes what it added with it, from the edge inwards, and the
/// rest stays where it was.
/// </summary>
public sealed class Stronghold
{
    /// <summary>However many hold it, half of a dimension at most. The other half is for everyone else, and for getting there.</summary>
    public const int MostWide = Land.Width / 2;
    /// <summary>Columns the stones themselves can be spread over, or a team could stretch its land by moving them along one at a time.</summary>
    public const int MostAcross = TeamBook.Most;

    /// <summary>The columns the stones stand in: the first of them, and how many.</summary>
    private readonly int _stones, _across;

    internal Stronghold(IReadOnlyList<Claim> claims)
    {
        Claims = claims;
        var offs = claims.Select(c => Land.Between(claims[0].X, c.X)).ToArray();
        (_stones, _across) = (claims[0].X + offs.Min(), offs.Max() - offs.Min() + 1);
        First = Land.Around(_stones - claims.Sum(c => c.West));
        Wide = _across + claims.Sum(c => c.West + c.East);
    }

    /// <summary>Whoever has a stone in it, the longest there first.</summary>
    public IReadOnlyList<Claim> Claims { get; }
    public DimensionId Dimension => Claims[0].Dimension;
    public bool IsCommon => Claims[0].IsCommon;
    /// <summary>The column furthest west.</summary>
    public int First { get; }
    /// <summary>How many columns.</summary>
    public int Wide { get; }

    public bool Covers(int x) => Land.Around(x - First) < Wide;

    /// <summary>Where a column is among the stones: 0 for any from the first of them to the last, and otherwise how far to the west (less than 0) or east of them all.</summary>
    public int Beside(int x)
    {
        var off = Land.Between(_stones, x);
        return off < 0 ? off : Math.Max(0, off - _across + 1);
    }

    public Claim? Of(string holder) => Claims.FirstOrDefault(c => c.Holder == holder);

    /// <summary>The stone standing at a spot, if one of these does.</summary>
    public Claim? StoneAt(int x, int row) => Claims.FirstOrDefault(c => c.Row == row && c.X == Land.Around(x));

    /// <summary>Whether a stone at a spot would touch one of these, corners too, without being too far from the rest.</summary>
    internal bool HasPlaceAt(int x, int row) =>
        Claims.Any(c => Math.Abs(Land.Between(c.X, x)) <= 1 && Math.Abs(c.Row - row) <= 1) && StoneAt(x, row) is null && _across + Math.Abs(Beside(x)) <= MostAcross;

    internal bool Overlaps(Stronghold other) => Dimension == other.Dimension && (Covers(other.First) || other.Covers(First));

    internal Stronghold With(Claim claim) => new([.. Claims, claim]);

    /// <summary>What is left without someone's stone, or null if that was all of it.</summary>
    internal Stronghold? Without(string holder) => Claims.Count(c => c.Holder != holder) == 0 ? null : new([.. Claims.Where(c => c.Holder != holder)]);

    internal Stronghold Change(string holder, Func<Claim, Claim> change) => new([.. Claims.Select(c => c.Holder == holder ? change(c) : c)]);

    /// <summary>Claims from a save or from a host, or null if they can't have been one stronghold.</summary>
    public static Stronghold? From(IReadOnlyList<Claim> claims)
    {
        if (claims.Count is < 1 or > TeamBook.Most || claims.Select(c => c.Holder).Distinct(StringComparer.Ordinal).Count() < claims.Count) return null;
        foreach (var c in claims)
            if (string.IsNullOrWhiteSpace(c.Holder) || c.IsCommon || c.Dimension != claims[0].Dimension || c.X is < 0 or >= Land.Width || c.Row is < 0 or >= Column.Height
                || c.West is < 0 or > 2 * ClaimBook.LastReach || c.East is < 0 or > 2 * ClaimBook.LastReach) return null;
        var all = new Stronghold(claims);
        return all.Wide <= MostWide && all._across <= MostAcross ? all : null;
    }
}
