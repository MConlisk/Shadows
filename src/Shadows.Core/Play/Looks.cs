namespace Shadows.Core.Play;

/// <summary>Something about how a person looks. Each is one digit of <see cref="Looks.Code"/>, so add new ones at the end.</summary>
public enum Feature : byte
{
    /// <summary>One of two figures. What there is to wear is cut for one or the other.</summary>
    Figure,
    Skin,
    Ears,
    Hair,
    HairColour,
    Hat,
    HatColour,
    Top,
    TopColour,
    Legs,
    LegsColour,
    /// <summary>The colour of a cape, or none.</summary>
    Cape,
}

// The pictures and the colours are the game's business. All the rules have to know is how many there are to choose from.

public enum Hair : byte { None, Short, Beard, Topknot, LongBeard, Swept, SweptBack, Curls, Loose, Flowered, Bun, Ponytail, Long, Bob, Tied, Braided }

public enum Hat : byte { None, Cap, Feathered, Goggles, Ribboned, Straw, Witch, Chaperon, Veil, Miner, Pumpkin, Winter, Rabbit, Scarf, Mask, Beak }

/// <summary>How somebody looks: a combination, like a dimension's, with one digit for each feature. There is no such thing as a wrong one.</summary>
public readonly record struct Looks
{
    /// <summary>How many there are of whatever has no names.</summary>
    public const int Skins = 8, HairColours = 12, Dyes = 16, Tops = 5, Trousers = 3;
    /// <summary>So many of the skins, the first of them, and of the colours of hair are ones that people have by themselves.</summary>
    public const int BornWith = 5, Grown = 9;
    private const int Bits = 4, Digit = (1 << Bits) - 1;

    public static readonly IReadOnlyList<Feature> Features = Enum.GetValues<Feature>();

    private static readonly int[] Many = [.. Features.Select(f => f switch
    {
        Feature.Figure or Feature.Ears => 2,
        Feature.Skin => Skins,
        Feature.Hair => Enum.GetValues<Hair>().Length,
        Feature.HairColour => HairColours,
        Feature.Hat => Enum.GetValues<Hat>().Length,
        Feature.Top => Tops,
        Feature.Legs => Trousers,
        _ => Dyes,
    })];

    private Looks(ulong code) => Code = code;

    public ulong Code { get; }

    public int this[Feature feature] => (int)(Code >> Bits * (int)feature) & Digit;

    /// <summary>How many ways a feature can be.</summary>
    public static int Choices(Feature feature) => Many[(int)feature];

    public Looks With(Feature feature, int choice)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(choice);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(choice, Choices(feature));
        var place = Bits * (int)feature;
        return new(Code & ~((ulong)Digit << place) | (ulong)choice << place);
    }

    public static bool TryRead(ulong code, out Looks looks)
    {
        looks = new(code);
        var read = looks;
        var isSound = code >> Bits * Many.Length == 0 && Features.All(f => read[f] < Choices(f));
        if (!isSound) looks = default;
        return isSound;
    }

    /// <summary>How somebody looks who hasn't said: nobody out of the ordinary, but always the same for the same name, on every screen.</summary>
    public static Looks Of(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        // Not the usual hash of a string, which is different each time the game is started.
        var roll = 14695981039346656037UL;
        foreach (var letter in name) roll = (roll ^ letter) * 1099511628211UL;
        var looks = default(Looks);
        foreach (var feature in Features)
        {
            roll = (roll ^ roll >> 29) * 0xBF58476D1CE4E5B9UL;
            var many = feature switch { Feature.Skin => BornWith, Feature.HairColour => Grown, Feature.Ears or Feature.Hat => 1, _ => Choices(feature) };
            looks = looks.With(feature, (int)((roll >> 32) % (ulong)many));
        }
        return looks;
    }

    /// <summary>Anyone at all.</summary>
    public static Looks Any(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        return Features.Aggregate(default(Looks), (looks, feature) => looks.With(feature, random.Next(Choices(feature))));
    }
}
