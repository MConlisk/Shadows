using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

internal static class Any
{
    public static readonly Land Land = new(1);
    public static readonly DimensionId Middle = DimensionId.Parse("7772-7987-7777");

    public static readonly Gen<DimensionId> Id = Gen.ULong[0, DimensionId.Count - 1].Select(c => new DimensionId(c));
    public static readonly Gen<Dial> Dial = Gen.Int[0, DimensionId.Dials - 1].Select(d => (Dial)d);

    /// <summary>A click that really moves, whatever the dial is at.</summary>
    public static DimensionId Click(DimensionId id, Dial dial) => id.Turn(dial, id[dial] < 8 ? 1 : -1);

    public static (Journey Journey, EditBook Edits, ClaimBook Claims, Lands Lands) NewJourney(DimensionId? at = null, int x = 0, string name = "ash")
    {
        var edits = new EditBook();
        var claims = new ClaimBook();
        var lands = new Lands(Land, edits, claims);
        return (new Journey(name, lands, claims, at ?? Middle, x), edits, claims, lands);
    }
}
