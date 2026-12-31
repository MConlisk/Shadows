namespace Shadows.Core.Worlds;

/// <summary>How hard a world is on the people in it. Chosen when it is made, and the same for everyone there. Stored as a byte.</summary>
public enum Mode : byte
{
    /// <summary>You keep what you carry when you fall, and a claim stone keeps everyone else from breaking what is on its land.</summary>
    Normal,
    /// <summary>All you carry stays where you fell, for whoever finds it, and any stronghold can be broken into.</summary>
    Hardcore,
}
