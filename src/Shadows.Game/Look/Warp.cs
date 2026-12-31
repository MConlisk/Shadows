using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Shadows.Game.Look;

/// <summary>
/// The ripple through shadow when a new dimension has taken the whole view. It bends the picture out from the walker,
/// lights the edges of what has come into view as it goes, and then it is gone. It is only ever a moment at the end of a walk.
/// </summary>
internal sealed class Warp : IDisposable
{
    /// <summary>Seconds it lasts.</summary>
    public const double Lasts = 1.2;
    /// <summary>Where on the picture the walker is: in the middle, at about the waist.</summary>
    private static readonly Vector2 Walker = new(0.5f, 0.66f);
    private readonly Shader? _shader;

    public Warp(GraphicsDevice device, SpriteBatch batch) => _shader = Shader.TryMake(device, batch, "warp", ["Land"], ["When", "Place"]);

    public bool HasShader => _shader is not null;

    /// <summary>Whether there is a ripple to show just now.</summary>
    public static bool IsOn(double since) => since >= 0 && since < Lasts;

    /// <summary>How plainly a glow shows instead, on a computer that can't run the shader.</summary>
    public static float PlainShare(double since) => IsOn(since) ? (float)(1 - since / Lasts) : 0;

    /// <summary>Draws the picture with the ripple on it.</summary>
    public void Draw(SpriteBatch batch, Texture2D picture, Rectangle to, SamplerState how, View view, double since)
    {
        if (_shader is null) return;
        _shader["When"] = new Vector4((float)since, (float)Lasts, 0, 0);
        _shader["Place"] = new Vector4(Walker.X, Walker.Y, view.Size.X, view.Size.Y);
        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, how, effect: _shader);
        batch.Draw(picture, to, Color.White);
        batch.End();
    }

    public void Dispose() => _shader?.Dispose();
}
