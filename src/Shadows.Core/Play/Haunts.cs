using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>
/// The dead of every ruin that the corruption has got to. As long as it hasn't they lie where they fell, and only the traps are
/// left to keep anybody out. Once it has, they get up: skeletons, who go for whoever comes near on foot, and ghasts, who come
/// through the walls and throw cold fire from as far off as they can see.
///
/// Each has a place in the ruin and goes back to it, so nobody who only passes by has them after them for long. Whoever is
/// brought down stays down, and once the last of them is there is nobody to keep anyone from what is in it.
/// </summary>
/// <param name="tell">Tells a player something, if they are here.</param>
internal sealed class Haunts(Lands lands, Herd herd, Fighters fighters, Missiles missiles, Random random, Action<string, Notice> tell)
{
    /// <summary>Columns from a ruin that somebody has to be within for any of them to be up.</summary>
    private const int Wakes = 90;
    /// <summary>How far from the ruin they go after anybody.</summary>
    private const int Guards = 36;
    /// <summary>How near somebody has to come to be noticed: on the same floor, near enough. After that they aren't lost sight of so soon.</summary>
    private const int Notices = 26, NoticesTall = 8, Follows = 40, FollowsTall = 24;
    private const double Tending = 0.5;

    /// <summary>How far off a ghast keeps, and how fast what it throws is.</summary>
    private const double Aloof = 8.5, FireSpeed = 11, BetweenFires = 2.6;
    /// <summary>Seconds that one keeps off for, and then comes at somebody for.</summary>
    private const double KeepsOff = 4.5, ComesAt = 1.8;

    private double _untilTended;

    public void Step(IReadOnlyCollection<Journey> people, double dt)
    {
        if ((_untilTended -= dt) > 0) return;
        _untilTended = Tending;
        foreach (var person in people)
        {
            if (person.Fallen > 0) continue;
            foreach (var id in new[] { person.Here, person.Curtain.Heading }.Distinct())
                foreach (var ruin in lands.Sites.In(id))
                    if (!ruin.IsHold && ruin.IsNear(person.Body.Column, (int)person.Body.Feet, Wakes) && lands.HasGone(ruin)) herd.Muster(ruin, people, (post, at, what) => Raise(what == Post.Ghast ? BeastKind.Ghast : BeastKind.Skeleton, id, at.X + 0.5, at.Row + 1, new Duty(ruin) { Post = post, Stand = at }));
        }
    }

    /// <summary>One of the dead has been put back where it belongs, for good.</summary>
    public void Fell(Beast dead)
    {
        if (dead.Duty is not { Post: { } post, Hold: { } ruin } || !lands.Sites.Slay(ruin.Key, 1UL << post)) return;
        if (Enumerable.Range(0, ruin.Posts.Count).All(n => lands.Sites.IsSlain(ruin, n))) foreach (var who in dead.HurtBy) tell(who, new(NoticeKind.RuinQuiet));
    }

    /// <summary>One that belongs nowhere, for setting a scene.</summary>
    public Beast Loose(BeastKind kind, DimensionId id, double x, double feet) => Raise(kind, id, x, feet, new Duty());

    private Beast Raise(BeastKind kind, DimensionId id, double x, double feet, Duty duty)
    {
        var dead = herd.Add(new Beast(herd.NextId, kind, id, x, feet) { Duty = duty, Mind = Live });
        dead.Body.Face(dead.Way = random.Next(2) * 2 - 1);
        return dead;
    }

    /// <summary>One tick of one of them.</summary>
    private void Live(Beast dead, IReadOnlyCollection<Journey> people, double dt)
    {
        var (body, duty) = (dead.Body, dead.Duty!);
        duty.Reload -= dt;
        dead.SinceSwing += dt;
        var prey = herd.PreyOf(dead, people, p => (duty.Hold is not { } ruin || ruin.IsNear(p.Body.Column, (int)p.Body.Feet, Guards)) && IsNoticed(p));
        duty.IsRoused = prey is not null;
        if (dead.Kind == BeastKind.Ghast)
        {
            Haunt(dead, duty, prey, dt);
            return;
        }
        Fighters.Connect(dead, duty, prey, dt);
        if (prey is not null) fighters.Fight(dead, duty, prey, dt);
        else if (duty.Post is null) fighters.Step(dead, 0.5f * Idle(dead), false, false, false, dt);
        else if (Math.Abs(Land.Between(body.X, duty.Stand.X + 0.5)) > 1.2 || Math.Abs(body.Feet - duty.Stand.Row - 1) > 1.5) fighters.Walk(dead, duty, duty.Stand, dt, false);
        else fighters.Step(dead, 0, false, false, false, dt);

        // Whoever has hurt it is noticed, however far off they did it from.
        bool IsNoticed(Journey p)
        {
            var (across, up) = (Math.Abs(Land.Between(body.X, p.Body.X)), Math.Abs(p.Body.Feet - body.Feet));
            return duty.IsRoused || dead.HurtBy.Contains(p.Name) ? across < Follows && up < FollowsTall : across < Notices && up < NoticesTall;
        }
    }

    /// <summary>A ghast hangs about where it can throw fire at somebody, and now and then comes straight at them.</summary>
    private void Haunt(Beast ghast, Duty duty, Journey? prey, double dt)
    {
        var (body, build) = (ghast.Body, ghast.Nature.Build);
        // Up and down a little, however still it is otherwise, and no two of them together.
        var sway = 1.1 * Math.Sin(ghast.Id + 2.2 * (duty.Floats += dt));
        if (prey is null)
        {
            var (toX, toY) = duty.Post is null ? (6.0 * Idle(ghast), 0.0) : (Land.Between(body.X, duty.Stand.X + 0.5), duty.Stand.Row - 1 - body.Feet);
            Toward(toX, toY, build.Walk);
            return;
        }
        var (dx, dy) = (Land.Between(body.X, prey.Body.X), prey.Body.Waist - body.Waist);
        var way = dx < 0 ? -1 : 1;
        if (ghast.Mood <= 0) (ghast.IsOff, ghast.Mood) = (!ghast.IsOff, ghast.IsOff ? ComesAt : KeepsOff * (0.7 + 0.6 * random.NextDouble()));
        if (ghast.IsOff) Toward(dx - way * Aloof, dy - 3, build.Walk * 1.4);
        else Toward(dx, dy, build.Run);
        body.Face(way);

        if (body.Touches(prey.Body) && prey.Hurt(ghast.Harm, way, Foe.Of(ghast))) (ghast.IsOff, ghast.Mood) = (true, KeepsOff);
        if (duty.Reload > 0 || !ghast.IsOff || !fighters.IsClear(ghast.Dimension, (body.X, body.Waist), (body.X + dx, prey.Body.Waist))) return;
        var far = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        (duty.Reload, ghast.SinceSwing) = (BetweenFires * (0.8 + 0.4 * random.NextDouble()), 0);
        missiles.Launch(MissileKind.ColdFire, ghast.Dimension, body.X + way * 0.8, body.Waist, dx / far * FireSpeed, dy / far * FireSpeed, ghast.Harm, Foe.Of(ghast));

        void Toward(double x, double y, double speed)
        {
            var off = Math.Sqrt(x * x + y * y);
            var by = off < 0.5 ? 0 : Math.Min(speed, 2 * off) / off;
            // It never goes far from where it belongs, whoever it is after.
            if (duty.Hold is { } ruin && !ruin.IsNear((int)Math.Floor(body.X + Math.Sign(x) * 2), Guards)) x = 0;
            body.Drift(x * by, y * by + sway, dt);
        }
    }

    /// <summary>Which way one goes that has nowhere to be.</summary>
    private int Idle(Beast dead)
    {
        if (dead.Mood <= 0) (dead.Way, dead.Mood) = (random.Next(-1, 2), 1 + 3 * random.NextDouble());
        return dead.Way;
    }
}
