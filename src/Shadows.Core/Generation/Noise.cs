using System.Runtime.CompilerServices;

namespace Shadows.Core.Generation;

/// <summary>
/// Smooth randomness that repeats along x, so a dimension joins up with itself.
///
/// Uses only addition, multiplication, comparison and floor, which every machine rounds the same way. Sines and powers
/// may differ in the last digit between processors, and one digit is enough to put a player inside a wall on someone
/// else's screen. Keep them out of here.
/// </summary>
public static class Noise
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Hash(ulong seed, int x, int y, int z = 0)
    {
        unchecked
        {
            var h = seed ^ ((uint)x * 0x9E3779B97F4A7C15UL) ^ ((uint)y * 0xC2B2AE3D27D4EB4FUL) ^ ((uint)z * 0x165667B19E3779F9UL);
            h ^= h >> 32;
            h *= 0xD6E8FEB86659FD93UL;
            h ^= h >> 32;
            h *= 0xD6E8FEB86659FD93UL;
            h ^= h >> 32;
            return (uint)h;
        }
    }

    /// <summary>An even spread from 0 up to, but not including, 1.</summary>
    public static float Unit(ulong seed, int x, int y, int z = 0) => (Hash(seed, x, y, z) >> 8) * (1f / (1 << 24));

    /// <summary>Gradient noise in two dimensions, roughly -1 to 1, repeating every <paramref name="period"/> cells of x.</summary>
    public static float At(ulong seed, float x, float y, int period)
    {
        var (xi, xf) = Split(x);
        var (yi, yf) = Split(y);
        var (x0, x1) = (Wrap(xi, period), Wrap(xi + 1, period));
        var (u, v) = (Fade(xf), Fade(yf));
        var near = Lerp(Slope(Hash(seed, x0, yi), xf, yf), Slope(Hash(seed, x1, yi), xf - 1, yf), u);
        var far = Lerp(Slope(Hash(seed, x0, yi + 1), xf, yf - 1), Slope(Hash(seed, x1, yi + 1), xf - 1, yf - 1), u);
        return Lerp(near, far, v) * 1.35f;
    }

    /// <summary>Gradient noise in three dimensions, roughly -1 to 1, repeating every <paramref name="period"/> cells of x.</summary>
    public static float At(ulong seed, float x, float y, float z, int period)
    {
        var (xi, xf) = Split(x);
        var (yi, yf) = Split(y);
        var (zi, zf) = Split(z);
        var (x0, x1) = (Wrap(xi, period), Wrap(xi + 1, period));
        var (u, v, w) = (Fade(xf), Fade(yf), Fade(zf));
        return Lerp(Layer(zi, zf), Layer(zi + 1, zf - 1), w) * 1.1f;

        float Layer(int zc, float dz)
        {
            var top = Lerp(Slope(Hash(seed, x0, yi, zc), xf, yf, dz), Slope(Hash(seed, x1, yi, zc), xf - 1, yf, dz), u);
            var bottom = Lerp(Slope(Hash(seed, x0, yi + 1, zc), xf, yf - 1, dz), Slope(Hash(seed, x1, yi + 1, zc), xf - 1, yf - 1, dz), u);
            return Lerp(top, bottom, v);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static (int Whole, float Part) Split(float v)
    {
        var whole = (int)MathF.Floor(v);
        return (whole, v - whole);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Wrap(int v, int period)
    {
        var m = v % period;
        return m < 0 ? m + period : m;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Fade(float t) => t * t * t * (t * (t * 6 - 15) + 10);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Slope(uint h, float x, float y) => (h & 7) switch
    {
        0 => x + y,
        1 => x - y,
        2 => -x + y,
        3 => -x - y,
        4 => 1.4142135f * x,
        5 => -1.4142135f * x,
        6 => 1.4142135f * y,
        _ => -1.4142135f * y,
    };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Slope(uint h, float x, float y, float z)
    {
        var k = h & 15;
        var u = k < 8 ? x : y;
        var v = k < 4 ? y : k is 12 or 14 ? x : z;
        return ((k & 1) == 0 ? u : -u) + ((k & 2) == 0 ? v : -v);
    }
}
