using Microsoft.Xna.Framework;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>The window onto the land, in the game's own chunky pixels, eight to a square.</summary>
internal sealed class View
{
    private const int Wide = 640, Tall = 360;
    /// <summary>The least anybody sees.</summary>
    public static readonly Point Usual = new(Wide, Tall);
    /// <summary>A little inside the curtain, so land never changes where it can be seen.</summary>
    private const int Widest = (2 * Curtain.Reach - 4) * Sheet.Unit;

    private double _x, _y;
    private bool _placed;

    public int Scale { get; private set; } = 2;
    public Point Size { get; private set; } = new(Wide, Tall);
    /// <summary>Where the picture starts in the window, if the window is wider than anyone may see.</summary>
    public Point Inset { get; private set; }
    /// <summary>World pixel at the top left.</summary>
    public Point Corner { get; private set; }

    public void Fit(Point window)
    {
        Scale = Math.Max(1, Math.Min(window.X / Wide, window.Y / Tall));
        Size = new Point(Math.Min(Widest, window.X / Scale), Math.Min(Widest * 9 / 16, window.Y / Scale));
        Inset = new Point((window.X - Size.X * Scale) / 2, (window.Y - Size.Y * Scale) / 2);
    }

    public void Follow(Body body, double dt)
    {
        var (x, y) = (body.X * Sheet.Unit, (body.Feet - 2.5) * Sheet.Unit);
        if (!_placed) (_x, _y, _placed) = (x, y, true);
        _x = x; // Held dead centre: the curtain is measured from the walker.
        _y = Math.Abs(y - _y) > 60 * Sheet.Unit ? y : _y + (y - _y) * (1 - Math.Exp(-dt * 9)); // Woken somewhere else, not fallen there.
        Look();
    }

    /// <summary>Goes straight to somewhere, as if somebody stood there.</summary>
    public void Place(double x, double feet)
    {
        (_x, _y, _placed) = (x * Sheet.Unit, (feet - 2.5) * Sheet.Unit, true);
        Look();
    }

    private void Look() =>
        Corner = new Point((int)Math.Floor(_x) - Size.X / 2, (int)Math.Floor(_y) - Size.Y * 9 / 16);

    /// <summary>Where the mouse is on the picture.</summary>
    public Point PixelAt(Point mouse) => new((int)Math.Floor((mouse.X - Inset.X) / (double)Scale), (int)Math.Floor((mouse.Y - Inset.Y) / (double)Scale));

    public Spot SpotAt(Point mouse)
    {
        var at = PixelAt(mouse) + Corner;
        return new Spot(FloorTile(at.X), FloorTile(at.Y));
    }

    public static int FloorTile(int pixel) => (int)Math.Floor(pixel / (double)Sheet.Unit);
}
