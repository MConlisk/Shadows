using Shadows.Game.Hands;
using Shadows.Game.Look;

namespace Shadows.Game.Screens;

/// <summary>One thing the window can be showing.</summary>
internal interface IScreen : IDisposable
{
    /// <summary>One tick. Returns what to show from now on: nearly always itself, or null to close the game.</summary>
    IScreen? Step();
    void Draw(double dt);
}

/// <summary>What every screen has the use of.</summary>
internal sealed record Shell(Stage Stage, Input Input, Profile Profile);
