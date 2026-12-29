using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Shadows.Game.Look;

/// <summary>
/// What everything flat is drawn on: words, panels, the belt. It lies over the land and has a size of its own, so that words
/// are as easy to read whatever size the land is drawn at. Whatever is on it is measured in units, and a unit is always a
/// whole number of the window's pixels.
/// </summary>
internal sealed class Glass(SpriteBatch batch)
{
    /// <summary>There are never fewer units than this.</summary>
    private const int Wide = 640, Tall = 360;

    public int Scale { get; private set; } = 2;
    public Point Size { get; private set; } = new(Wide, Tall);

    public void Fit(Point window)
    {
        Scale = Math.Max(1, Math.Min(window.X / Wide, window.Y / Tall));
        Size = new Point((window.X + Scale - 1) / Scale, (window.Y + Scale - 1) / Scale);
    }

    /// <summary>Starts drawing on it. To be followed by the end of the batch, as any other is.</summary>
    public void Begin(bool isSmooth = false) =>
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, isSmooth ? SamplerState.LinearClamp : SamplerState.PointClamp, transformMatrix: Matrix.CreateScale(Scale));

    /// <summary>Where the mouse is on it.</summary>
    public Point PixelAt(Point mouse) => new((int)Math.Floor(mouse.X / (double)Scale), (int)Math.Floor(mouse.Y / (double)Scale));

    /// <summary>Where on it something is that is so many units into the picture of the land.</summary>
    public Vector2 Over(View view, Vector2 unit) => (view.Inset.ToVector2() + unit * (view.Zoom * View.Fine)) / Scale;

    public Rectangle Over(View view, Rectangle part)
    {
        var (from, to) = (Over(view, part.Location.ToVector2()), Over(view, new Vector2(part.Right, part.Bottom)));
        return new Rectangle((int)from.X, (int)from.Y, (int)(to.X - from.X), (int)(to.Y - from.Y));
    }
}
