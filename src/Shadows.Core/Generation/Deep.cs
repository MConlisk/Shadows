namespace Shadows.Core.Generation;

/// <summary>
/// The kinds of country there are under the ground. Each fold has its own few, and the bottom fold is one kind from side
/// to side: a sea of fire with islands of black glass standing in it.
/// </summary>
public enum DeepBiome : byte
{
    /// <summary>Caves lined with crystal, in the first fold under the shallow ground.</summary>
    CrystalCaves,
    /// <summary>Great hollow balls of crystal grown inside the rock.</summary>
    GiantGeode,
    /// <summary>A sea in a cavern, with a sandy floor and pillars of rock standing out of it.</summary>
    DeepOcean,
    /// <summary>Vast caverns in the second fold, their rock and air full of crystal.</summary>
    GiantCrystalCaverns,
    /// <summary>Caverns in the second fold with their lower reaches under water.</summary>
    FloodedCaverns,
    /// <summary>Caverns in the second fold, dry from top to bottom.</summary>
    DryCaverns,
    /// <summary>The bottom fold: obsidian islands in a deep lake of lava, with tunnels of fire in the rock over it.</summary>
    LavaTunnels,
}

/// <summary>The three folds of a world, one under the other, each as tall as the whole world once was.</summary>
public static class Folds
{
    /// <summary>Rows in one fold.</summary>
    public const int Height = 1024;
    /// <summary>How many folds there are, sky to bedrock.</summary>
    public const int Count = 3;
    /// <summary>The first row of the first fold's own kind of under-country. Above it is the shallow ground.</summary>
    public const int DeepFrom = 512;
    /// <summary>First row of the bottom fold, where the lava is.</summary>
    public const int Bottom = 2 * Height;
}
