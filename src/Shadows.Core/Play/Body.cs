using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>Someone made of flesh in a world made of squares. Distances are in squares, and rows grow downward.</summary>
public sealed class Body(double x, double feet)
{
    public const double HalfWidth = 0.8;
    public const double Height = 2.8;

    private const double WalkSpeed = 10, RunSpeed = 16, SwimSpeed = 6;
    private const double Gravity = 62, JumpSpeed = 24, FallLimit = 42;
    private const double GroundGrip = 90, AirGrip = 45;
    private const double Hair = 1e-6;

    /// <summary>The middle, side to side.</summary>
    public double X { get; private set; } = x;
    /// <summary>The bottom of the feet.</summary>
    public double Feet { get; private set; } = feet;
    public double SpeedX { get; private set; }
    public double SpeedY { get; private set; }
    public bool Grounded { get; private set; }
    public bool Swimming { get; private set; }
    public int Facing { get; private set; } = 1;
    public int Column => (int)Math.Floor(X);

    public void Step(Func<int, int, Tile> tileAt, float walk, bool run, bool jump, double dt)
    {
        ArgumentNullException.ThrowIfNull(tileAt);
        // Someone built a dimension away, and their echo rose where you were standing.
        LiftClear(tileAt);
        walk = Math.Clamp(walk, -1, 1);
        if (walk != 0) Facing = Math.Sign(walk);
        Swimming = tileAt(Column, (int)Math.Floor(Feet - Height * 0.4)) == Tile.Water;

        var want = walk * (Swimming ? SwimSpeed : run ? RunSpeed : WalkSpeed);
        SpeedX = Approach(SpeedX, want, (Grounded ? GroundGrip : AirGrip) * dt);
        if (Swimming) SpeedY = Approach(SpeedY, jump ? -9 : 3.5, 55 * dt);
        else if (jump && Grounded) SpeedY = -JumpSpeed;
        else SpeedY = Math.Min(FallLimit, SpeedY + Gravity * dt * (jump || SpeedY > 0 ? 1 : 1.9)); // Let go early for a small hop.

        var wasGrounded = Grounded && SpeedY >= 0;
        Sideways(tileAt, SpeedX * dt, wasGrounded);
        Upright(tileAt, SpeedY * dt);
        if (wasGrounded && !Grounded && Hits(tileAt, X, Feet + 1.05)) StepDown(tileAt);
    }

    /// <summary>Raises someone who finds themselves inside something until they are clear of it.</summary>
    internal void LiftClear(Func<int, int, Tile> tileAt)
    {
        while (Feet > 0 && Hits(tileAt, X, Feet)) Feet = Math.Ceiling(Feet - Hair) - 1;
    }

    public bool Covers(Spot s) => s.X + 1 > X - HalfWidth && s.X < X + HalfWidth && s.Row + 1 > Feet - Height && s.Row < Feet;

    private void Sideways(Func<int, int, Tile> tileAt, double by, bool canStep)
    {
        if (by == 0) return;
        var x = X + by;
        if (!Hits(tileAt, x, Feet)) X = x;
        else if (canStep && !Hits(tileAt, X, Feet - 1) && !Hits(tileAt, x, Feet - 1)) (X, Feet) = (x, Math.Ceiling(Feet - Hair) - 1);
        else
        {
            X = by > 0 ? Math.Floor(x + HalfWidth) - HalfWidth : Math.Ceiling(x - HalfWidth) + HalfWidth;
            SpeedX = 0;
        }
    }

    private void Upright(Func<int, int, Tile> tileAt, double by)
    {
        Grounded = false;
        var feet = Feet + by;
        if (!Hits(tileAt, X, feet))
        {
            Feet = feet;
            return;
        }
        Grounded = by > 0;
        Feet = by > 0 ? Math.Floor(feet) : Math.Ceiling(feet - Height) + Height;
        SpeedY = 0;
    }

    /// <summary>Keeps feet on the ground walking down a slope, instead of a little fall at every square.</summary>
    private void StepDown(Func<int, int, Tile> tileAt)
    {
        var feet = Math.Floor(Feet + 1.05);
        if (Hits(tileAt, X, feet)) return;
        (Feet, SpeedY, Grounded) = (feet, 0, true);
    }

    private static bool Hits(Func<int, int, Tile> tileAt, double x, double feet)
    {
        var (left, right) = ((int)Math.Floor(x - HalfWidth + Hair), (int)Math.Ceiling(x + HalfWidth - Hair));
        var (top, bottom) = ((int)Math.Floor(feet - Height + Hair), (int)Math.Ceiling(feet - Hair));
        for (var c = left; c < right; c++)
            for (var r = top; r < bottom; r++)
                if (tileAt(c, r).IsSolid()) return true;
        return false;
    }

    private static double Approach(double from, double to, double most) => from < to ? Math.Min(to, from + most) : Math.Max(to, from - most);
}
