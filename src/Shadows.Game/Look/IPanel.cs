using Shadows.Core.Play;

namespace Shadows.Game.Look;

/// <summary>Something opened over the land with a key. Only one is open at a time.</summary>
internal interface IPanel
{
    bool IsOpen { get; }
    /// <summary>It fills the screen, and nothing the keys do reaches the world.</summary>
    bool IsWhole => false;
    void Open(Journey journey);
    void Close();
    void Draw(Journey journey, Glass glass, in Palette p);
}
