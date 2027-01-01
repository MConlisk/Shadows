using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>How something is made: its size in squares and how it moves.</summary>
public readonly record struct Build(double HalfWidth, double Height, double Walk, double Run, double Jump, bool Climbs = false)
{
    public static readonly Build Person = new(0.8, 2.8, 10, 16, 24, Climbs: true);
}

/// <summary>Everything that decides where a body goes next.</summary>
public readonly record struct BodyState(double X, double Feet, double SpeedX, double SpeedY, bool Grounded, int Facing);

/// <summary>One block of something that is moving, and so isn't in any square.</summary>
internal readonly record struct Box(double Left, double Top)
{
    public double Right => Left + 1;
    public double Bottom => Top + 1;
}

/// <summary>Someone made of flesh in a world made of squares. Distances are in squares, and rows grow downward.</summary>
public sealed class Body(double x, double feet, Build build)
{
    private const double SwimSpeed = 6, ClimbSpeed = 9;
    private const double Gravity = 62, FallLimit = 42;
    private const double GroundGrip = 90, AirGrip = 45;
    private const double Hair = 1e-6;
    /// <summary>Half the width of someone side-on, as they are on a ladder. One square is room enough for that.</summary>
    private const double SideOn = 0.3;

    // How much room it takes up right now, side to side. Worked out afresh from where it is, so there is nothing to send or save.
    private double _half = build.HalfWidth;
    // Whatever is moving near it this step.
    private IReadOnlyList<Box> _moving = [];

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
    /// <summary>What they can see is seen from here.</summary>
    public double Eyes => Feet - Build.Height * 0.86;

    public BodyState State
    {
        get => new(X, Feet, SpeedX, SpeedY, Grounded, Facing);
        internal set => (X, Feet, SpeedX, SpeedY, Grounded, Facing) = value;
    }

    public void Step(Func<int, int, Tile> tileAt, float walk, bool run, bool jump, double dt, bool down = false) => Step(tileAt, [], walk, run, jump, dt, down);

    internal void Step(Func<int, int, Tile> tileAt, IReadOnlyList<Box> moving, float walk, bool run, bool jump, double dt, bool down = false)
    {
        ArgumentNullException.ThrowIfNull(tileAt);
        _moving = moving;
        // Someone built a dimension away, and their echo rose where you were standing.
        LiftClear(tileAt);
        // Pressing down reaches for a ladder under the feet, to go down through a floor.
        var ladder = Build.Climbs ? LadderAt(tileAt, down) : null;
        if (ladder is not null) _half = SideOn;
        walk = Math.Clamp(walk, -1, 1);
        if (walk != 0) Facing = Math.Sign(walk);
        Swimming = tileAt(Column, (int)Math.Floor(Feet - Build.Height * 0.4)) is Tile.Water or Tile.Lava;
        var climbing = ladder is not null;

        var want = walk * (Swimming ? Math.Min(SwimSpeed, Build.Walk) : run ? Build.Run : Build.Walk);
        // Climbing draws you to the middle of the ladder, where the hole in the floor above is.
        if (ladder is { } rungs && walk == 0 && (jump || down)) want = SpeedX = Math.Clamp((rungs + 0.5 - X) / dt, -5, 5);
        SpeedX = Approach(SpeedX, want, (Grounded ? GroundGrip : AirGrip) * dt);
        if (Swimming) SpeedY = Approach(SpeedY, jump ? -9 : 3.5, 55 * dt);
        else if (climbing && (jump || down || !Grounded)) SpeedY = jump ? Math.Min(-ClimbSpeed, SpeedY + Gravity * dt) : Approach(SpeedY, down ? ClimbSpeed : 0, 300 * dt);
        else if (jump && Grounded) SpeedY = -Build.Jump;
        else SpeedY = Math.Min(FallLimit, SpeedY + Gravity * dt * (jump || SpeedY > 0 ? 1 : 1.9)); // Let go early for a small hop.

        var wasGrounded = Grounded && SpeedY >= 0;
        Sideways(tileAt, SpeedX * dt, wasGrounded || climbing);
        Upright(tileAt, SpeedY * dt);
        if (wasGrounded && !Grounded && Hits(tileAt, X, Feet + 1.05)) StepDown(tileAt);
    }

    /// <summary>One step for something that flies, toward a speed of its choosing.</summary>
    internal void Fly(Func<int, int, Tile> tileAt, IReadOnlyList<Box> moving, double wantX, double wantY, double dt)
    {
        _moving = moving;
        LiftClear(tileAt);
        if (Math.Abs(wantX) > 0.5) Facing = Math.Sign(wantX);
        (SpeedX, SpeedY) = (Approach(SpeedX, wantX, 30 * dt), Approach(SpeedY, wantY, 30 * dt));
        Sideways(tileAt, SpeedX * dt, false);
        Upright(tileAt, SpeedY * dt);
    }

    /// <summary>One step for something that nothing is in the way of, toward a speed of its choosing.</summary>
    internal void Drift(double wantX, double wantY, double dt)
    {
        if (Math.Abs(wantX) > 0.5) Facing = Math.Sign(wantX);
        (SpeedX, SpeedY, Grounded) = (Approach(SpeedX, wantX, 24 * dt), Approach(SpeedY, wantY, 24 * dt), false);
        (X, Feet) = (X + SpeedX * dt, Math.Clamp(Feet + SpeedY * dt, Build.Height + 1, Worlds.Column.Height - 8));
    }

    /// <summary>Turned to look one way, whichever way it is going.</summary>
    internal void Face(int way) => Facing = way;

    /// <summary>Thrown by a blow.</summary>
    internal void Knock(double speedX, double speedY) => (SpeedX, SpeedY, Grounded) = (speedX, speedY, false);

    /// <summary>Whether two bodies touch, with the ring of the world taken into account.</summary>
    public bool Touches(Body other) =>
        Math.Abs(Land.Between(X, other.X)) < Build.HalfWidth + other.Build.HalfWidth && Feet > other.Feet - other.Build.Height && other.Feet > Feet - Build.Height;

    /// <summary>Raises someone who finds themselves inside something until they are clear of it. If only a shoulder is in a wall, they step away from that.</summary>
    internal void LiftClear(Func<int, int, Tile> tileAt)
    {
        _half = Build.HalfWidth;
        if (!Hits(tileAt, X, Feet)) return;
        if (Build.Climbs)
        {
            // If all there is in the way is a step, they are on top of that.
            var (isByLadder, isByWall) = (LadderAt(tileAt, true) is not null, Hits(tileAt, X, Math.Ceiling(Feet - Hair) - 1));
            if (!isByLadder && isByWall && TryStepAside(tileAt)) return;
            // Come off a ladder in a narrow shaft, they stay side-on until there is room for their shoulders.
            if (isByLadder || isByWall)
            {
                _half = SideOn;
                if (!Hits(tileAt, X, Feet)) return;
                _half = Build.HalfWidth;
            }
        }
        while (Feet > 0 && Hits(tileAt, X, Feet)) Feet = Math.Ceiling(Feet - Hair) - 1;
    }

    /// <summary>Takes a shoulder out of a wall, if there is room for them right beside it.</summary>
    private bool TryStepAside(Func<int, int, Tile> tileAt)
    {
        var (west, east) = (Math.Floor(X + _half) - _half, Math.Ceiling(X - _half) + _half);
        var (near, far) = X - west < east - X ? (west, east) : (east, west);
        foreach (var x in (ReadOnlySpan<double>)[near, far])
        {
            if (Hits(tileAt, x, Feet)) continue;
            X = x;
            return true;
        }
        return false;
    }

    /// <summary>Whether this is what it is standing on.</summary>
    internal bool IsOn(in Box box) => Grounded && Math.Abs(Feet - box.Top) < 0.01 && IsAbreast(box, X);

    internal bool Overlaps(in Box box) => Overlaps(box, X, Feet);

    /// <summary>Whether a block is anywhere above or below it, were it standing here.</summary>
    internal bool IsAbreast(in Box box, double x) => box.Left < x + _half - Hair && box.Right > x - _half + Hair;

    /// <summary>Whether there is room for it somewhere.</summary>
    internal bool Fits(Func<int, int, Tile> tileAt, IReadOnlyList<Box> moving, double x, double feet)
    {
        _moving = moving;
        return !Hits(tileAt, x, feet);
    }

    /// <summary>Moved by whatever it is standing on, or by whatever ran into it.</summary>
    internal void Carry(double x, double feet)
    {
        // Pushed up from below, it is standing on what pushed it.
        if (feet < Feet && SpeedY >= 0) (SpeedY, Grounded) = (0, true);
        (X, Feet) = (x, feet);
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
            // Up against the nearest thing that way: the edge of a square, or of something moving.
            var stop = !HitsLand(tileAt, x, Feet) ? x : by > 0 ? Math.Floor(x + _half) - _half : Math.Ceiling(x - _half) + _half;
            foreach (var box in _moving) if (Overlaps(box, x, Feet)) stop = by > 0 ? Math.Min(stop, Math.Max(X, box.Left - _half)) : Math.Max(stop, Math.Min(X, box.Right + _half));
            (X, SpeedX) = (stop, 0);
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
        var stop = !HitsLand(tileAt, X, feet) ? feet : by > 0 ? Math.Floor(feet) : Math.Ceiling(feet - Build.Height) + Build.Height;
        foreach (var box in _moving) if (Overlaps(box, X, feet)) stop = by > 0 ? Math.Min(stop, box.Top) : Math.Max(stop, box.Bottom + Build.Height);
        (Feet, SpeedY) = (stop, 0);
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
        if (HitsLand(tileAt, x, feet)) return true;
        // Nearly always there is nothing to look through.
        for (var n = 0; n < _moving.Count; n++) if (Overlaps(_moving[n], x, feet)) return true;
        return false;
    }

    private bool Overlaps(in Box box, double x, double feet) => IsAbreast(box, x) && box.Top < feet - Hair && box.Bottom > feet - Build.Height + Hair;

    private bool HitsLand(Func<int, int, Tile> tileAt, double x, double feet)
    {
        var (left, right) = ((int)Math.Floor(x - _half + Hair), (int)Math.Ceiling(x + _half - Hair));
        var (top, bottom) = ((int)Math.Floor(feet - Build.Height + Hair), (int)Math.Ceiling(feet - Hair));
        for (var c = left; c < right; c++)
            for (var r = top; r < bottom; r++)
                if (tileAt(c, r).IsSolid()) return true;
        return false;
    }

    /// <summary>The column of the nearest ladder within reach, if there is one.</summary>
    private int? LadderAt(Func<int, int, Tile> tileAt, bool underfoot)
    {
        int? nearest = null;
        for (var c = (int)Math.Floor(X - Build.HalfWidth); c < X + Build.HalfWidth; c++)
            for (var r = (int)Math.Floor(Waist); r < Feet + (underfoot ? 0.5 : 0); r++)
                if (tileAt(c, r) == Tile.Ladder && (nearest is not { } n || Math.Abs(c + 0.5 - X) < Math.Abs(n + 0.5 - X))) nearest = c;
        return nearest;
    }

    private static double Approach(double from, double to, double most) => from < to ? Math.Min(to, from + most) : Math.Max(to, from - most);
}
