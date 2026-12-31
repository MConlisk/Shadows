namespace Shadows.Core.Dimensions;

/// <summary>How clearly someone in one dimension shows in another.</summary>
public static class Sight
{
    /// <summary>The furthest anyone can be seen through shadow, in clicks, counted across every dial together.</summary>
    public const int Reach = 4;

    /// <summary>1 when you share a dimension, fading with every click between you, and 0 beyond <see cref="Reach"/>.</summary>
    public static float Between(DimensionId here, DimensionId there) => here.ClicksTo(there) switch
    {
        0 => 1f,
        1 => 0.60f,
        2 => 0.42f,
        3 => 0.27f,
        Reach => 0.15f,
        _ => 0f,
    };
}
