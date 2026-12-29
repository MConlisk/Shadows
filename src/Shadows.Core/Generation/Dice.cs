using Shadows.Core.Dimensions;

namespace Shadows.Core.Generation;

/// <summary>Chance that falls the same way for everyone. What comes of it is part of the land, and so there is nothing to save or to send.</summary>
internal sealed class Dice(ulong seed, DimensionId id, int what)
{
    private readonly ulong _key = unchecked(seed ^ id.Code * 0x9E3779B97F4A7C15UL);
    private int _rolls;

    /// <summary>From 0 up to, but not including, some number.</summary>
    public int Next(int sides) => (int)(Noise.Hash(_key, what, _rolls++, 801) % (uint)sides);

    /// <summary>From one number to another, and either of them can come up.</summary>
    public int Between(int least, int most) => least + Next(most - least + 1);

    public bool Chance(float share) => (Noise.Hash(_key, what, _rolls++, 801) >> 8) * (1f / (1 << 24)) < share;

    public T Of<T>(params ReadOnlySpan<T> some) => some[Next(some.Length)];
}
