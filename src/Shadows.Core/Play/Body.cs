using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>How something is made: its size in squares and how it moves.</summary>
public readonly record struct Build(double HalfWidth, double Height, double Walk, double Run, double Jump)
{
    public static readonly Build Person = new(0.8, 2.8, 10, 16, 24);
}

/// <summary>Everything that decides where a body goes next.</summary>
public readonly record struct BodyState(double X, double Feet, double SpeedX, double SpeedY, bool Grounded, int Facing);

/// <summary>Someone made of flesh in a world made of squares. Distances are in squares, and rows grow downward.</summary>
public sealed class Body(double x, double feet, Build build)
{
    private const double SwimSpeed = 6;
    private const double Gravity = 62, FallLimit = 42;
    private const double GroundGrip = 90, AirGrip = 45;
    private const double Hair = 1e-6;

    public Body(double x, double feet) : this(x, feet, Build.Person) { }

    public Build Build { get; } = build;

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
    /// <summary>The middle, up and down.</summary>
    public double Waist => Feet - Build.Height / 2;

    public BodyState State
    {
        get => new(X, Feet, SpeedX, SpeedY, Grounded, Facing);
        internal set => (X, Feet, SpeedX, SpeedY, Grounded, Facing) = value;
    }

    public void Step(Func<int, int, Tile> tileAt, float walk, bool run, bool jump, double dt)
    {
        ArgumentNullException.ThrowIfNull(tileAt);
        // Someone built a dimension away, and their echo rose where you were standing.
        LiftClear(tileAt);
        walk = Math.Clamp(walk, -1, 1);
        if (walk != 0) Facing = Math.Sign(walk);
        Swimming = tileAt(Column, (int)Math.Floor(Feet - Build.Height * 0.4)) == Tile.Water;

        var want = walk * (Swimming ? Math.Min(SwimSpeed, Build.Walk) : run ? Build.Run : Build.Walk);
        SpeedX = Approach(SpeedX, want, (Grounded ? GroundGrip : AirGrip) * dt);
        if (Swimming) SpeedY = Approach(SpeedY, jump ? -9 : 3.5, 55 * dt);
        else if (jump && Grounded) SpeedY = -Build.Jump;
        else SpeedY = Math.Min(FallLimit, SpeedY + Gravity * dt * (jump || SpeedY > 0 ? 1 : 1.9)); // Let go early for a small hop.

        var wasGrounded = Grounded && SpeedY >= 0;
        Sideways(tileAt, SpeedX * dt, wasGrounded);
        Upright(tileAt, SpeedY * dt);
        if (wasGrounded && !Grounded && Hits(tileAt, X, Feet + 1.05)) StepDown(tileAt);
    }

    /// <summary>One step for something that flies, toward a speed of its choosing.</summary>
    public void Fly(Func<int, int, Tile> tileAt, double wantX, double wantY, double dt)
    {
        ArgumentNullException.ThrowIfNull(tileAt);
        LiftClear(tileAt);
        if (Math.Abs(wantX) > 0.5) Facing = Math.Sign(wantX);
        (SpeedX, SpeedY) = (Approach(SpeedX, wantX, 30 * dt), Approach(SpeedY, wantY, 30 * dt));
        Sideways(tileAt, SpeedX * dt, false);
        Upright(tileAt, SpeedY * dt);
    }

    /// <summary>Thrown by a blow.</summary>
    internal void Knock(double speedX, double speedY) => (SpeedX, SpeedY, Grounded) = (speedX, speedY, false);

    /// <summary>Whether two bodies touch, with the ring of the world taken into account.</summary>
    public bool Touches(Body other) =>
        Math.Abs(Land.Between(X, other.X)) < Build.HalfWidth + other.Build.HalfWidth && Feet > other.Feet - other.Build.Height && other.Feet > Feet - Build.Height;

    /// <summary>Raises someone who finds themselves inside something until they are clear of it.</summary>
    internal void LiftClear(Func<int, int, Tile> tileAt)
    {
        while (Feet > 0 && Hits(tileAt, X, Feet)) Feet = Math.Ceiling(Feet - Hair) - 1;
    }

    public bool Covers(Spot s) => s.X + 1 > X - Build.HalfWidth && s.X < X + Build.HalfWidth && s.Row + 1 > Feet - Build.Height && s.Row < Feet;

    private void Sideways(Func<int, int, Tile> tileAt, double by, bool canStep)
    {
        if (by == 0) return;
        var x = X + by;
        if (!Hits(tileAt, x, Feet)) X = x;
        else if (canStep && !Hits(tileAt, X, Feet - 1) && !Hits(tileAt, x, Feet - 1)) (X, Feet) = (x, Math.Ceiling(Feet - Hair) - 1);
        else
        {
            X = by > 0 ? Math.Floor(x + Build.HalfWidth) - Build.HalfWidth : Math.Ceiling(x - Build.HalfWidth) + Build.HalfWidth;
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
        Feet = by > 0 ? Math.Floor(feet) : Math.Ceiling(feet - Build.Height) + Build.Height;
        SpeedY = 0;
    }

    /// <summary>Keeps feet on the ground walking down a slope, instead of a little fall at every square.</summary>
    private void StepDown(Func<int, int, Tile> tileAt)
    {
        var feet = Math.Floor(Feet + 1.05);
        if (Hits(tileAt, X, feet)) return;
        (Feet, SpeedY, Grounded) = (feet, 0, true);
    }

    private bool Hits(Func<int, int, Tile> tileAt, double x, double feet)
    {
        var (left, right) = ((int)Math.Floor(x - Build.HalfWidth + Hair), (int)Math.Ceiling(x + Build.HalfWidth - Hair));
        var (top, bottom) = ((int)Math.Floor(feet - Build.Height + Hair), (int)Math.Ceiling(feet - Hair));
        for (var c = left; c < right; c++)
            for (var r = top; r < bottom; r++)
                if (tileAt(c, r).IsSolid()) return true;
        return false;
    }

    private static double Approach(double from, double to, double most) => from < to ? Math.Min(to, from + most) : Math.Max(to, from - most);
}
