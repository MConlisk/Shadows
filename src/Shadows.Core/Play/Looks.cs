namespace Shadows.Core.Play;

/// <summary>Something about how a person looks. Each is one digit of <see cref="Looks.Code"/>, so add new ones at the end.</summary>
public enum Feature : byte
{
    Skin,
    Hair,
    HairColour,
    Beard,
    Headwear,
    Clothes,
    ClothesColour,
    TrimColour,
    LegsColour,
}

// The pictures and the colours are the game's business. All the rules have to know is how many there are to choose from.

public enum Hair : byte { None, Cropped, Swept, Curly, Long, Ponytail, Braid, Bun, Crest }

public enum Beard : byte { None, Stubble, Moustache, Chin, Full, Long }

public enum Headwear : byte { None, Hood, Hat, Cap, Band }

public enum Clothes : byte { Cloak, Tunic, Coat, Robe, Vest, Poncho }

/// <summary>How somebody looks: a combination, like a dimension's, with one digit for each feature. There is no such thing as a wrong one.</summary>
public readonly record struct Looks
{
    /// <summary>The colours there are of each kind.</summary>
    public const int Skins = 12, HairColours = 12, Dyes = 16;
    private const int Bits = 4, Digit = (1 << Bits) - 1;

    public static readonly IReadOnlyList<Feature> Features = Enum.GetValues<Feature>();

    private static readonly int[] Many = [.. Features.Select(f => f switch
    {
        Feature.Skin => Skins,
        Feature.Hair => Enum.GetValues<Hair>().Length,
        Feature.HairColour => HairColours,
        Feature.Beard => Enum.GetValues<Beard>().Length,
        Feature.Headwear => Enum.GetValues<Headwear>().Length,
        Feature.Clothes => Enum.GetValues<Clothes>().Length,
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

    /// <summary>How somebody looks who hasn't said: hooded and cloaked, in colours that go with their name, so they are the same on every screen.</summary>
    public static Looks Of(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        // Not the usual hash of a string, which is different each time the game is started.
        var roll = 14695981039346656037UL;
        foreach (var letter in name) roll = (roll ^ letter) * 1099511628211UL;
        var looks = default(Looks).With(Feature.Headwear, (int)Play.Headwear.Hood).With(Feature.Clothes, (int)Play.Clothes.Cloak);
        foreach (var feature in new[] { Feature.Skin, Feature.Hair, Feature.HairColour, Feature.ClothesColour, Feature.TrimColour, Feature.LegsColour })
        {
            roll = (roll ^ roll >> 29) * 0xBF58476D1CE4E5B9UL;
            looks = looks.With(feature, (int)((roll >> 32) % (ulong)Choices(feature)));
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
