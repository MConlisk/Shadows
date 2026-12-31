using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Shadows.Core.Dimensions;

/// <summary>
/// The combination that opens one dimension: twelve dials of sixteen notches, one hexadecimal digit each.
/// That is 16^12, about 281 trillion dimensions, and every one of them fits in 48 bits.
///
/// Each dial is a full circle, like a clock face with sixteen hours. The town's dimension is at the top of all twelve. The
/// furthest anyone can go from it is half way round every one, and past that they are on their way back up.
/// </summary>
public readonly record struct DimensionId
{
    public const int Dials = 12;
    public const int Notches = 16;
    public const ulong Count = 1UL << (Dials * BitsPerDial);
    /// <summary>The furthest apart two settings of one dial can be, in clicks.</summary>
    public const int HalfWay = Notches / 2;
    /// <summary>The furthest apart two dimensions can be, in clicks.</summary>
    public const int Furthest = Dials * HalfWay;
    private const int BitsPerDial = 4;

    /// <summary>The first notch of every dial: the dimension the town is in.</summary>
    public static readonly DimensionId Top;
    /// <summary>Half way round every dial from the town: the dimension where the darkness lives.</summary>
    public static readonly DimensionId Bottom = Top.Across;

    public DimensionId(ulong code)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(code, Count);
        Code = code;
    }

    public ulong Code { get; }

    /// <summary>The notch a dial is set to, 0 to 15, clockwise from the top.</summary>
    public int this[Dial dial] => (int)(Code >> Shift(dial)) & (Notches - 1);

    /// <summary>
    /// How near a dial is to one of its notches: 1 at it, 0 half way round from it, and an even step for every click between.
    /// Whatever a dial changes is measured like this, so that it joins up with itself and no click is bigger than another.
    /// </summary>
    public float Nearness(Dial dial, int notch) => 1 - ClicksBetween(this[dial], notch) / (float)HalfWay;

    /// <summary>The dimension that is half way round every dial from this one.</summary>
    public DimensionId Across
    {
        get
        {
            var id = this;
            for (var d = Dial.Light; (int)d < Dials; d++) id = id.Turn(d, HalfWay);
            return id;
        }
    }

    public DimensionId With(Dial dial, int notch)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(notch);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(notch, Notches);
        return new DimensionId((Code & ~((ulong)(Notches - 1) << Shift(dial))) | ((ulong)notch << Shift(dial)));
    }

    /// <summary>Turns a dial so many clicks clockwise, or if there are fewer than none, the other way. It goes round and round.</summary>
    public DimensionId Turn(Dial dial, int clicks) => With(dial, Around(this[dial] + clicks));

    /// <summary>The short way round a dial to where it is in another dimension, in clicks: clockwise if it is more than 0.</summary>
    public int WayTo(DimensionId other, Dial dial) => Around(other[dial] - this[dial] + HalfWay - 1) - HalfWay + 1;

    /// <summary>How many single clicks lie between two dimensions. This is how far apart they are in shadow.</summary>
    public int ClicksTo(DimensionId other)
    {
        var clicks = 0;
        for (var d = Dial.Light; (int)d < Dials; d++) clicks += ClicksBetween(this[d], other[d]);
        return clicks;
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Code >> 32 & 0xFFFF:X4}-{Code >> 16 & 0xFFFF:X4}-{Code & 0xFFFF:X4}");

    public static DimensionId Parse(string text) =>
        TryParse(text, out var id) ? id : throw new FormatException($"'{text}' is not a place in shadow: that takes {Dials} digits, 0 to 9 and A to F.");

    public static bool TryParse([NotNullWhen(true)] string? text, out DimensionId id)
    {
        id = default;
        var digits = text?.Replace("-", "", StringComparison.Ordinal).Trim();
        if (digits is not { Length: Dials } || !ulong.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code)) return false;
        id = new DimensionId(code);
        return true;
    }

    private static int Around(int notch) => notch & (Notches - 1);

    private static int ClicksBetween(int one, int other) => Math.Abs(one - other) is var apart && apart > HalfWay ? Notches - apart : apart;

    private static int Shift(Dial dial) => (Dials - 1 - (int)dial) * BitsPerDial;
}
