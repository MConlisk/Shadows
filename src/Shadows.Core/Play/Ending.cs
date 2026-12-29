namespace Shadows.Core.Play;

/// <summary>How a world came to its end. Stored as a byte: add new ones at the end.</summary>
public enum Outcome : byte
{
    /// <summary>It hasn't.</summary>
    None,
    /// <summary>The heart of the darkness was stopped, and there is no more of it.</summary>
    Won,
    /// <summary>The corruption took the whole of the town.</summary>
    Lost,
}

/// <summary>The end of a world. There is only ever one, it is everybody's, and nothing happens in the world after it.</summary>
/// <param name="Who">Everyone who had a hand in it, if it was won.</param>
/// <param name="Played">Seconds that anybody was playing until then.</param>
public readonly record struct Ending(Outcome How, string Who = "", double Played = 0)
{
    public bool IsOver => How != Outcome.None;

    internal bool IsSound => Enum.IsDefined(How) && Who is not null && Played is >= 0 and < 1e12;
}
