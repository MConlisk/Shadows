using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Core.Play;

/// <summary>What lives in shadow. Sent and saved as a byte: add new ones at the end.</summary>
public enum BeastKind : byte
{
    /// <summary>Heavy, short-sighted, and runs straight at you. Open country and mountains, by day.</summary>
    Tusker,
    /// <summary>Small, quick, and lives in caves, and in hot sand and clay.</summary>
    Skitter,
    /// <summary>Flies. Drawn to the light you carry through woods, marshes and fungus.</summary>
    Lampmoth,
    /// <summary>Fast, and leaps. Comes out where the sun is down.</summary>
    Gloamhound,
    /// <summary>Slow, and very hard to stop. In deep rock, in burnt land and among crystal, and wherever haze hides the ground.</summary>
    Husk,
    /// <summary>Somebody who lives by taking what others have. Never far from a hold of theirs, and so not to be met just anywhere.</summary>
    Bandit,
    /// <summary>One with a bow. They stay where they can see from.</summary>
    BanditArcher,
    /// <summary>Whoever leads a hold. It falls when they do.</summary>
    BanditChief,
}

/// <summary>What is always true of a kind of beast.</summary>
/// <param name="Leaves">What there is to take from one, and how much of it. People have other things on them (<see cref="Hoards.OnBandit"/>).</param>
/// <param name="IsSteady">A blow hardly puts it off.</param>
public sealed record Nature(Build Build, double Health, double Harm, bool Flies, (Good What, int Count) Leaves, bool IsSteady = false);

public static class Bestiary
{
    /// <summary>Squares under the surface where caves begin and where the deep does.</summary>
    internal const int Below = 12;
    private const int Deep = 130;

    public static Nature Of(BeastKind kind) => kind switch
    {
        BeastKind.Tusker => new(new(1.3, 1.9, 5, 14, 19), 44, 13, false, (Good.Hide, 3)),
        BeastKind.Skitter => new(new(0.7, 0.9, 7, 11, 19), 20, 8, false, (Good.Shell, 1)),
        BeastKind.Lampmoth => new(new(0.7, 1.2, 5, 9, 0), 18, 7, true, (Good.Dust, 2)),
        BeastKind.Gloamhound => new(new(1.1, 1.6, 7, 15, 22), 30, 11, false, (Good.Hide, 2)),
        BeastKind.Husk => new(new(0.9, 3.0, 3, 5, 19), 80, 20, false, (Good.Shell, 4)),
        BeastKind.Bandit => new(Build.Person with { Walk = 7, Run = 12 }, 42, 12, false, default),
        BeastKind.BanditArcher => new(Build.Person with { Walk = 7, Run = 11 }, 30, 10, false, default),
        BeastKind.BanditChief => new(Build.Person with { Walk = 7, Run = 11 }, 150, 19, false, default, IsSteady: true),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    /// <summary>What becomes of a bandit once the corruption has got to where they live.</summary>
    public static Nature Corrupted(this Nature nature) => nature with { Health = nature.Health * 1.9, Harm = nature.Harm * 1.6, Build = nature.Build with { Walk = nature.Build.Walk * 1.2, Run = nature.Build.Run * 1.2 } };

    /// <summary>What a bandit's weapon is made of. The further from the town, the better.</summary>
    public static Grade ArmsOf(DimensionId id, bool isCorrupted) => Hoards.GradeOf(id, isCorrupted);

    /// <summary>Whether this is a person, who has gone bad, and not a beast.</summary>
    public static bool IsBandit(this BeastKind kind) => kind is >= BeastKind.Bandit and <= BeastKind.BanditChief;

    /// <summary>
    /// What might be met in one kind of country in a dimension, some squares under its surface. So finding the beast you
    /// were asked to hunt means knowing the country it likes.
    /// </summary>
    public static IEnumerable<BeastKind> LivingIn(DimensionId id, Biome biome, int depth)
    {
        if (depth >= Below)
        {
            yield return BeastKind.Skitter;
            if (depth >= Deep) yield return BeastKind.Husk;
            yield break;
        }
        if (!Sun.IsUp(id)) yield return BeastKind.Gloamhound;
        else if (biome is Biome.Meadow or Biome.Woods or Biome.Highlands or Biome.Frost or Biome.Badlands) yield return BeastKind.Tusker;
        if (biome is Biome.Woods or Biome.Marsh or Biome.Glowcaps) yield return BeastKind.Lampmoth;
        if (biome is Biome.Dunes or Biome.Badlands) yield return BeastKind.Skitter;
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
    /// <summary>A bandit from a hold that the corruption has got to.</summary>
    public bool IsCorrupted { get; init; }
    /// <summary>What they are standing on, if it is on its way somewhere: the number of a machine, or 0.</summary>
    public int Rides { get; init; }
}
