using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

/// <summary>
/// The corruption, which is the reach of the one darkness there is for the whole world. It starts at the root of it, at the
/// bottom of every dial, and spreads through shadow toward the town at the top. Within each dimension it also creeps both
/// ways round the world, from the column its root is in, so whoever stands in its way can watch it come.
///
/// Which land it is on follows from how far it reaches and nothing else, so one number is all there is to keep or to send.
/// </summary>
public sealed class Blight
{
    /// <summary>How many clicks it must spread to get round the world in one dimension.</summary>
    public const int Lap = 8;
    /// <summary>As far as it can reach. The town square is the last of all the land to go.</summary>
    public const double Most = DimensionId.Furthest + Lap;

    private readonly ClaimBook _claims;

    internal Blight(ClaimBook claims, Town town) => (_claims, Root) = (claims, Land.Around(town.Middle + Land.Width / 2));

    /// <summary>The column it spreads from, half way round the world from the town.</summary>
    public int Root { get; }

    /// <summary>How far it reaches, in clicks from the bottom of every dial.</summary>
    public double Reach { get; internal set => field = Math.Clamp(value, 0, Most); }

    /// <summary>It has the town.</summary>
    public bool HasTown => Reach >= Most;

    /// <summary>How far it has still to go before it has the town, in clicks.</summary>
    public double FromTown => Most - Reach;

    /// <summary>How far it has gone beyond a column, or if it has yet to come to it, how far off it is, less than 0. In clicks.</summary>
    public double DepthAt(DimensionId id, int x) => Reach - id.ClicksTo(DimensionId.Bottom) - Lap * Math.Abs(Land.Between(Root, x)) / (Land.Width / 2.0);

    /// <summary>
    /// Whether land is corrupted. In a normal world a claim stone keeps it off, as it does everything else. In a hardcore
    /// one nothing does.
    /// </summary>
    public bool IsOn(DimensionId id, int x) => (DepthAt(id, x) > 0 || HasTown) && !(_claims.Mode == Mode.Normal && _claims.At(id, x) is { IsCommon: false });
}
