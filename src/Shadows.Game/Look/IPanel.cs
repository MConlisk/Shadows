using Shadows.Core.Play;

namespace Shadows.Game.Look;

/// <summary>Something opened over the land with a key. Only one is open at a time.</summary>
internal interface IPanel
{
    bool IsOpen { get; }
    void Open(Journey journey);
    void Close();
    void Draw(Journey journey, View view, in Palette p);
}
