using Microsoft.Xna.Framework;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game.Look;

/// <summary>Where somebody is, to be drawn there.</summary>
internal readonly record struct Stance(double X, double Feet)
{
    public static Stance Of(Body body) => new(body.X, body.Feet);

    /// <summary>Somewhere between this and the next, unless that is too far off to have been walked to.</summary>
    public Stance To(Stance next, double share) =>
        Math.Abs(next.X - X) > 1 || Math.Abs(next.Feet - Feet) > 2 ? next : new(X + (next.X - X) * share, Feet + (next.Feet - Feet) * share);
}

/// <summary>
/// The window onto the land. Whatever is in the land is placed in units, eight to a square, and drawn with two pixels to each
/// of those. What is flat on the screen isn't placed here at all but on the <see cref="Glass"/>.
/// </summary>
internal sealed class View
{
    /// <summary>Pixels of the picture to a unit.</summary>
    public const int Fine = 2;
    /// <summary>A window that is as small as there is any use for, for a picture of the land that is to go on a card.</summary>
    public static readonly Point Small = new(640, 360);
    /// <summary>The least anybody sees from the top to the bottom, in squares.</summary>
    private const int Down = 29;
    /// <summary>A little inside the curtain, so land never changes where it can be seen.</summary>
    private const int Widest = (2 * Curtain.Reach - 4) * Sheet.Unit;

    private double _x, _y;
    private bool _placed;
    /// <summary>What the corner is off a whole unit by.</summary>
    private Vector2 _slip;

    /// <summary>How many pixels of the window one of the picture's takes. It can be one and a half, but nothing finer than that.</summary>
    public float Zoom { get; private set; } = 1;
    /// <summary>How much of the land there is in the picture, in units.</summary>
    public Point Size { get; private set; } = Small;
    public Point Pixels => new(Size.X * Fine, Size.Y * Fine);
    /// <summary>Where the picture starts in the window, if the window is wider than anyone may see.</summary>
    public Point Inset { get; private set; }
    /// <summary>The unit at the top left.</summary>
    public Point Corner { get; private set; }
    /// <summary>The same to the nearest pixel.</summary>
    public Vector2 From => Corner.ToVector2() + _slip;

    /// <summary>From units, less the <see cref="Corner"/>, to pixels of the picture.</summary>
    public Matrix Lens => Matrix.CreateTranslation(-_slip.X, -_slip.Y, 0) * Flat;
    /// <summary>The same for what fills the picture wherever that is.</summary>
    public static Matrix Flat { get; } = Matrix.CreateScale(Fine, Fine, 1);

    public void Fit(Point window)
    {
        Zoom = Math.Max(2, 2 * window.Y / (Down * Sheet.Unit * Fine)) / 2f;
        var unit = Zoom * Fine;
        Size = new Point(Math.Min(Widest, (int)Math.Ceiling(window.X / unit)), (int)Math.Ceiling(window.Y / unit));
        Inset = new Point(Math.Max(0, (int)(window.X - Size.X * unit) / 2), 0);
    }

    /// <summary>What of the window the picture fills. A little of it can be past the edges.</summary>
    public Rectangle Frame => new(Inset.X, Inset.Y, (int)(Size.X * Fine * Zoom), (int)(Size.Y * Fine * Zoom));

    public void Follow(Stance at, double dt)
    {
        var (x, y) = (at.X * Sheet.Unit, (at.Feet - 2.5) * Sheet.Unit);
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

    private void Look()
    {
        var (left, top) = (Math.Floor(_x * Fine) / Fine - Size.X / 2, Math.Floor(_y * Fine) / Fine - Size.Y * 10 / 16);
        Corner = new Point((int)Math.Floor(left), (int)Math.Floor(top));
        _slip = new Vector2((float)(left - Corner.X), (float)(top - Corner.Y));
    }

    /// <summary>What square the mouse is over.</summary>
    public Spot SpotAt(Point mouse) => new(TileAt((mouse.X - Inset.X) / (Zoom * Fine) + From.X), TileAt((mouse.Y - Inset.Y) / (Zoom * Fine) + From.Y));

    public static int FloorTile(int unit) => (int)Math.Floor(unit / (double)Sheet.Unit);

    private static int TileAt(float unit) => (int)Math.Floor(unit / Sheet.Unit);
}
