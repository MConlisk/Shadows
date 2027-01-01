using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Core.Play;

/// <summary>What lives in shadow. Sent and saved as a byte: add new ones at the end.</summary>
public enum BeastKind : byte
{
    /// <summary>Heavy, short-sighted, and runs straight at you. Open country and mountains, by day.</summary>
    Tusker,
    /// <summary>Draws in and rolls at whoever comes near. Lives in caves, and in hot sand and clay.</summary>
    Snail,
    /// <summary>A small cold flame. Drawn to the light you carry through woods, marshes and fungus.</summary>
    Wisp,
    /// <summary>Fast, and leaps. Comes out where the sun is down.</summary>
    Gloamhound,
    /// <summary>Slow, and very hard to stop. In deep rock, in burnt land and among crystal, and wherever haze hides the ground.</summary>
    Husk,
    /// <summary>Goes everywhere in hops. Wherever it is wet, and in caves.</summary>
    Slime,
    /// <summary>Somebody who lives by taking what others have. Never far from a hold of theirs, and so not to be met just anywhere.</summary>
    Bandit,
    /// <summary>One with a bow. They stay where they can see from.</summary>
    BanditArcher,
    /// <summary>Whoever leads a hold. It falls when they do.</summary>
    BanditChief,

    // There are some of these wherever anybody goes, and they mean nobody any harm until somebody does them some. That is, unless the corruption has got into them.
    /// <summary>Goes about in hops, and bolts.</summary>
    Rabbit,
    /// <summary>Never still for long. Under the ground as well as on it.</summary>
    Mouse,
    /// <summary>Down on the ground as often as not, until somebody comes near.</summary>
    Bird,
    /// <summary>Has never been in a hurry to get anywhere.</summary>
    Butterfly,

    // Whoever was in a ruin when it became one. They only get up again once the corruption has it, and then they keep everybody else out.
    /// <summary>With what is left of a sword.</summary>
    Skeleton,
    /// <summary>What there was besides the bones. No wall is anything to it, and it throws cold fire.</summary>
    Ghast,
}

/// <summary>What is always true of a kind of beast.</summary>
/// <param name="Leaves">What there is to take from one, and how much of it. People have other things on them (<see cref="Hoards.OnBandit"/>).</param>
/// <param name="IsSteady">A blow hardly puts it off.</param>
/// <param name="IsGhostly">It goes through walls as if there were none.</param>
public sealed record Nature(Build Build, double Health, double Harm, bool Flies, IReadOnlyList<(Good What, int Count)> Leaves, bool IsSteady = false, bool IsGhostly = false);

public static class Bestiary
{
    /// <summary>Squares under the surface where caves begin and where the deep does.</summary>
    internal const int Below = 12;
    private const int Deep = 130;

    // One immutable nature for each kind, in the order of BeastKind, so that making a beast never makes new ones.
    private static readonly Nature[] Natures =
    [
        new(new(1.25, 1.7, 5, 14, 19), 44, 13, false, Leaving((Good.Hide, 3), (Good.Meat, 3), (Good.Bone, 2), (Good.Money, 2))),
        new(new(0.65, 1.1, 5, 11, 19), 20, 8, false, Leaving((Good.Shell, 1), (Good.Meat, 1), (Good.Money, 1))),
        new(new(0.6, 1.3, 5, 9, 0), 18, 7, true, Leaving((Good.Dust, 2), (Good.Money, 1))),
        new(new(0.95, 1.3, 7, 15, 22), 30, 11, false, Leaving((Good.Hide, 2), (Good.Meat, 2), (Good.Bone, 1), (Good.Money, 2))),
        new(new(0.8, 2.8, 3, 5, 19), 80, 20, false, Leaving((Good.Shell, 4), (Good.Meat, 2), (Good.Bone, 2), (Good.Money, 3))),
        new(new(0.7, 0.9, 6, 9, 16), 24, 7, false, Leaving((Good.Dust, 1), (Good.Meat, 1), (Good.Money, 1))),
        new(Build.Person with { Walk = 7, Run = 12 }, 42, 12, false, []),
        new(Build.Person with { Walk = 7, Run = 11 }, 30, 10, false, []),
        new(Build.Person with { Walk = 7, Run = 11 }, 150, 19, false, [], IsSteady: true),
        new(new(0.5, 0.9, 5, 12, 15), 6, 3, false, Leaving((Good.Hide, 1), (Good.Meat, 1), (Good.Bone, 1), (Good.Money, 1))),
        new(new(0.35, 0.5, 5, 10, 13), 3, 2, false, Leaving((Good.Fiber, 1), (Good.Meat, 1), (Good.Bone, 1), (Good.Money, 1))),
        new(new(0.45, 0.7, 7, 11, 0), 5, 3, true, Leaving((Good.Fiber, 1), (Good.Meat, 1), (Good.Bone, 1), (Good.Money, 1))),
        new(new(0.35, 0.6, 3, 7, 0), 2, 2, true, Leaving((Good.Dust, 1), (Good.Money, 1))),
        new(Build.Person with { Walk = 6, Run = 10.5 }, 48, 14, false, Leaving((Good.Bone, 3), (Good.Money, 2))),
        new(new(0.8, 2.6, 4, 9, 0), 36, 12, true, Leaving((Good.Dust, 3), (Good.Bone, 1), (Good.Money, 3)), IsGhostly: true),
    ];

    public static Nature Of(BeastKind kind) => (uint)kind < (uint)Natures.Length ? Natures[(int)kind] : throw new ArgumentOutOfRangeException(nameof(kind));

    private static (Good What, int Count)[] Leaving(params (Good What, int Count)[] drops) => drops;

    /// <summary>What becomes of a bandit once the corruption has got to where they live, or of something small. There was so little to that to begin with that it has to be much more.</summary>
    public static Nature Corrupted(BeastKind kind)
    {
        var (nature, health, harm) = (Of(kind), kind.IsSmall() ? 4 : 1.9, kind.IsSmall() ? 2.5 : 1.6);
        return nature with { Health = nature.Health * health, Harm = nature.Harm * harm, Build = nature.Build with { Walk = nature.Build.Walk * 1.2, Run = nature.Build.Run * 1.2 } };
    }

    /// <summary>What a bandit's weapon is made of. The further from the town, the better.</summary>
    public static Grade ArmsOf(DimensionId id, bool isCorrupted) => Hoards.GradeOf(id, isCorrupted);

    /// <summary>Whether this is a person, who has gone bad, and not a beast.</summary>
    public static bool IsBandit(this BeastKind kind) => kind is >= BeastKind.Bandit and <= BeastKind.BanditChief;

    /// <summary>Something small, that there are some of everywhere and that leaves everybody be who leaves it be.</summary>
    public static bool IsSmall(this BeastKind kind) => kind is >= BeastKind.Rabbit and <= BeastKind.Butterfly;

    /// <summary>One of the dead who guard a ruin that the corruption has.</summary>
    public static bool IsUndead(this BeastKind kind) => kind is BeastKind.Skeleton or BeastKind.Ghast;

    /// <summary>Which of the small ones there may be on the ground or under it, and over water. There is always something.</summary>
    internal static BeastKind[] SmallOnes(bool isBelow, bool isWet) => (isBelow, isWet) switch
    {
        (_, true) => [BeastKind.Bird, BeastKind.Butterfly],
        (true, _) => [BeastKind.Mouse, BeastKind.Bird, BeastKind.Butterfly],
        _ => [BeastKind.Rabbit, BeastKind.Mouse, BeastKind.Bird, BeastKind.Butterfly],
    };

    /// <summary>
    /// What might be met in one kind of country in a dimension, some squares under its surface. So finding the beast you
    /// were asked to hunt means knowing the country it likes.
    /// </summary>
    public static IEnumerable<BeastKind> LivingIn(DimensionId id, Biome biome, int depth)
    {
        if (depth >= Below)
        {
            yield return BeastKind.Snail;
            yield return BeastKind.Slime;
            if (depth >= Deep) yield return BeastKind.Husk;
            yield break;
        }
        if (!Sun.IsUp(id)) yield return BeastKind.Gloamhound;
        else if (biome is Biome.Meadow or Biome.Woods or Biome.Highlands or Biome.Frost or Biome.Badlands) yield return BeastKind.Tusker;
        if (biome is Biome.Woods or Biome.Marsh or Biome.Glowcaps) yield return BeastKind.Wisp;
        if (biome is Biome.Marsh or Biome.Glowcaps) yield return BeastKind.Slime;
        if (biome is Biome.Dunes or Biome.Badlands) yield return BeastKind.Snail;
        // And in the thickest of the haze, whatever is under it.
        if (biome is Biome.Ashes or Biome.Shards || id.Nearness(Dial.Air, 9) >= 0.75f) yield return BeastKind.Husk;
    }

    /// <summary>How much stronger beasts are, the further from the town. Twice as hard to bring down thirty clicks out.</summary>
    public static double Toughness(DimensionId id) => 1 + id.ClicksTo(Town.Dimension) / 30.0;

    public static double Fierceness(DimensionId id) => 1 + id.ClicksTo(Town.Dimension) / 60.0;
}

/// <summary>What can be seen of what someone is carrying.</summary>
/// <param name="IsHoldingCard">They are holding a card up. What is on it is their own business.</param>
public readonly record struct Outfit(Item Held, Grade? Helm, Grade? Mail, Grade? Boots, bool IsHoldingCard = false)
{
    public static Outfit Of(Journey journey) => new(journey.Held, journey.Best(Gear.Helm), journey.Best(Gear.Mail), journey.Best(Gear.Boots), journey.CardInHand is not null);
}

/// <summary>Anyone or anything else, wherever in shadow they are. A person has a name, and so has a vendor; a beast has a kind; a bundle has the name of whoever dropped it.</summary>
public sealed record Sighting(int Id, BeastKind? Kind, string Name, DimensionId Dimension, double X, double Feet, int Facing)
{
    /// <summary>0 to 1.</summary>
    public float Health { get; init; } = 1;
    /// <summary>How far through a swing they are. At rest it is 1.</summary>
    public float Swing { get; init; } = 1;
    public bool Grounded { get; init; } = true;
    public Outfit Outfit { get; init; }
    public Looks Looks { get; init; }
    public bool IsBundle { get; init; }
    /// <summary>What they deal in, if this is somebody who wanders from place to place to do it.</summary>
    public VendorKind? Vendor { get; init; }
    /// <summary>A bandit from a hold that the corruption has got to, or something small that it has got into.</summary>
    public bool IsCorrupted { get; init; }
    /// <summary>What they are standing on, if it is on its way somewhere: the number of a machine, or 0.</summary>
    public int Rides { get; init; }
}
