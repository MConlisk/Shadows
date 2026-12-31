using Shadows.Game.Hands;
using Shadows.Game.Look;

namespace Shadows.Game.Screens;

/// <summary>One thing the window can be showing.</summary>
internal interface IScreen : IDisposable
{
    /// <summary>One tick. Returns what to show from now on: nearly always itself, or null to close the game.</summary>
    IScreen? Step();
    /// <param name="dt">Seconds since the last picture.</param>
    /// <param name="share">How much of a tick has gone by since the last one, 0 to 1. A screen may be drawn more often than there are ticks, or less.</param>
    void Draw(double dt, double share);
}

/// <summary>What every screen has the use of.</summary>
internal sealed record Shell(Stage Stage, Input Input, Profile Profile);
