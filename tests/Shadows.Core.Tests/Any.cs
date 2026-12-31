using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Core.Tests;

internal static class Any
{
    public static readonly Land Land = new(1);
    /// <summary>The same, but with no ruins in it to stand where an echo would be.</summary>
    public static readonly Land Wilds = new(1) { IsWild = true };
    /// <summary>Somewhere quiet, a good way off from the town.</summary>
    public static readonly DimensionId Middle = DimensionId.Parse("3E42-1351-0644");

    public static readonly Gen<DimensionId> Id = Gen.ULong[0, DimensionId.Count - 1].Select(c => new DimensionId(c));
    public static readonly Gen<Dial> Dial = Gen.Int[0, DimensionId.Dials - 1].Select(d => (Dial)d);

    /// <summary>One click along a dial, which from its last notch is the first.</summary>
    public static DimensionId Click(DimensionId id, Dial dial) => id.Turn(dial, 1);

    /// <summary>A realm whose newcomers arrive somewhere quiet, and whose beasts do the same thing every time.</summary>
    public static Realm NewRealm(DimensionId? at = null, int x = 0, Mode mode = Mode.Normal) => new(random: new Random(7), mode: mode) { Arrivals = (at ?? Middle, x) };

    public static Traveller Enter(Realm realm, string name)
    {
        Assert.Equal(Entry.Welcome, realm.Join($"key of {name}", name, out var traveller));
        return traveller!;
    }

    /// <summary>Has someone learn all there is to learn, choose what to be, and put points into what they are asked to.</summary>
    public static void School(Character who, CharacterClass what, params ReadOnlySpan<(AttributeKind Kind, int To)> raise)
    {
        who.Learn(Character.ExperienceFor(Character.TopLevel));
        Assert.True(who.TryChoose(what));
        foreach (var (kind, to) in raise) while (who[kind] < to) Assert.True(who.TryRaise(kind), $"there aren't enough points for {kind}");
    }

    /// <summary>Sites of a kind under the bottom fold, near the darkness, where those kinds are.</summary>
    public static IReadOnlyList<Site> Under(SiteKind kind, int count, int what = 0)
    {
        var sites = new Sites(Land);
        var found = sites.In(DimensionId.Bottom).Where(s => s.Kind == kind).Take(count).ToList();
        for (var n = 0; found.Count < count && n < 20; n++)
            if (sites.Somewhere(DimensionId.Bottom, 0, 3, s => s.Kind == kind, what + n) is { } site && found.All(s => s.Key != site.Key)) found.Add(site);
        return found;
    }

    /// <summary>How much of something is lying about.</summary>
    public static long Lying(Realm realm, Item item) => realm.Bundles.Sum(b => b.Holds.Where(h => h.Item == item).Sum(h => (long)h.Count));

    public static (Journey Journey, EditBook Edits, ClaimBook Claims, Lands Lands) NewJourney(DimensionId? at = null, int x = 0, string name = "ash")
    {
        var edits = new EditBook();
        var claims = new ClaimBook();
        var lands = new Lands(Land, edits, claims);
        return (new Journey(name, lands, claims, at ?? Middle, x), edits, claims, lands);
    }
}
