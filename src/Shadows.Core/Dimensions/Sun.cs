namespace Shadows.Core.Dimensions;

/// <summary>Whether the sun is up, which in any one dimension it always is or never is.</summary>
public static class Sun
{
    /// <summary>Clicks from noon to sunset, and from sunrise to noon.</summary>
    public const int UntilSunset = DimensionId.HalfWay / 2;

    /// <summary>The sun is up in the upper half of the Light dial, sunrise and sunset too.</summary>
    public static bool IsUp(DimensionId id) => id.Nearness(Dial.Light, 0) >= 1 - UntilSunset / (float)DimensionId.HalfWay;
}
