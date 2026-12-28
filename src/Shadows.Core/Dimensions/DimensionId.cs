using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Shadows.Core.Dimensions;

/// <summary>
/// The combination that opens one dimension: twelve dials of sixteen notches, one hexadecimal digit each.
/// That is 16^12, about 281 trillion dimensions, and every one of them fits in 48 bits.
/// </summary>
public readonly record struct DimensionId
{
    public const int Dials = 12;
    public const int Notches = 16;
    public const ulong Count = 1UL << (Dials * BitsPerDial);
    private const int BitsPerDial = 4;

    public DimensionId(ulong code)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(code, Count);
        Code = code;
    }

    public ulong Code { get; }

    /// <summary>The notch a dial is set to, 0 to 15.</summary>
    public int this[Dial dial] => (int)(Code >> Shift(dial)) & (Notches - 1);

    /// <summary>The same setting as a share of the whole dial, 0 to 1.</summary>
    public float Share(Dial dial) => this[dial] / (float)(Notches - 1);

    public DimensionId With(Dial dial, int notch)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(notch);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(notch, Notches);
        return new DimensionId((Code & ~((ulong)(Notches - 1) << Shift(dial))) | ((ulong)notch << Shift(dial)));
    }

    /// <summary>Turns a dial, stopping at either end.</summary>
    public DimensionId Turn(Dial dial, int clicks) => With(dial, Math.Clamp(this[dial] + clicks, 0, Notches - 1));

    /// <summary>How many single clicks lie between two dimensions. This is how far apart they are in shadow.</summary>
    public int ClicksTo(DimensionId other)
    {
        var clicks = 0;
        for (var d = Dial.Light; (int)d < Dials; d++) clicks += Math.Abs(this[d] - other[d]);
        return clicks;
    }

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Code >> 32 & 0xFFFF:X4}-{Code >> 16 & 0xFFFF:X4}-{Code & 0xFFFF:X4}");

    public static DimensionId Parse(string text) =>
        TryParse(text, out var id) ? id : throw new FormatException($"'{text}' is not a combination of {Dials} hexadecimal digits.");

    public static bool TryParse([NotNullWhen(true)] string? text, out DimensionId id)
    {
        id = default;
        var digits = text?.Replace("-", "", StringComparison.Ordinal).Trim();
        if (digits is not { Length: Dials } || !ulong.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var code)) return false;
        id = new DimensionId(code);
        return true;
    }

    private static int Shift(Dial dial) => (Dials - 1 - (int)dial) * BitsPerDial;
}
