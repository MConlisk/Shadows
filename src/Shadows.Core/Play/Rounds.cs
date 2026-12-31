namespace Shadows.Core.Play;

/// <summary>How a round of the darkness came to its end. Stored as a byte: add new ones at the end.</summary>
public enum Outcome : byte
{
    /// <summary>None has yet.</summary>
    None,
    /// <summary>Its heart was beaten.</summary>
    Beaten,
    /// <summary>The corruption took the whole of the town, and killed everyone.</summary>
    Taken,
}

/// <summary>
/// Every round of the darkness that a world has been through. There is no last one: each time it is driven off, or has had
/// the town, it begins again.
/// </summary>
/// <param name="Beaten">How many were ended by beating the heart.</param>
/// <param name="Taken">How many cost the town.</param>
/// <param name="Last">How the last of them ended.</param>
/// <param name="By">Everyone who had a hand in it, if it was a beating.</param>
public readonly record struct Rounds(int Beaten = 0, int Taken = 0, Outcome Last = Outcome.None, string? By = null)
{
    /// <summary>Which one this is now, counted from 1.</summary>
    public int Now => Beaten + Taken + 1;

    internal Rounds With(Outcome how, string by) => new(Beaten + (how == Outcome.Beaten ? 1 : 0), Taken + (how == Outcome.Taken ? 1 : 0), how, by);

    internal bool IsSound => Beaten is >= 0 and < 1 << 24 && Taken is >= 0 and < 1 << 24 && Enum.IsDefined(Last) && Last switch
    {
        Outcome.Beaten => Beaten > 0,
        Outcome.Taken => Taken > 0,
        _ => Now == 1,
    };
}
