namespace Shadows.Game.Look;

/// <summary>Which picture somebody is in.</summary>
internal readonly record struct Doing(Act Act, int Frame);

/// <summary>
/// What everybody is doing, as far as can be seen: nobody says that they are running or that they have just gone down. Whoever
/// went somewhere since last time is walking there.
/// </summary>
internal sealed class Gaits
{
    /// <summary>How long to watch somebody for to tell how fast they are going.</summary>
    private const double Glance = 0.08;
    private const double Walks = 0.6, Runs = 11.5, Plunges = 17;
    private const int Many = 500;

    private readonly record struct Seen(double X, double Feet, double At, double Across, double Down, double? FellAt);

    private readonly Dictionary<int, Seen> _seen = [];

    /// <summary>Squares a second, east and down.</summary>
    public (double Across, double Down) SpeedOf(int id, double x, double feet, double time)
    {
        var last = Watch(id, x, feet, time);
        return (last.Across, last.Down);
    }

    /// <param name="id">Somebody's own, whatever kind of thing they are.</param>
    /// <param name="swing">How far through a blow they are, or 1.</param>
    public Doing Of(int id, double x, double feet, int facing, bool isGrounded, bool isDown, float swing, double time)
    {
        var last = Watch(id, x, feet, time);
        if (isDown)
        {
            // Whoever was lying there already when they were first seen didn't fall just now.
            if (last.FellAt is null) _seen[id] = last = last with { FellAt = last.Across == 0 && last.Down == 0 && last.At == time ? time - 5 : time };
            return new(Act.Die, Math.Min(People.CountOf(Act.Die) - 1, (int)((time - last.FellAt!.Value) * 13)));
        }
        if (last.FellAt is not null) _seen[id] = last with { FellAt = null };
        if (swing < 0.75f) return new(Act.Strike, Math.Min(People.CountOf(Act.Strike) - 1, (int)(swing / 0.75f * People.CountOf(Act.Strike))));
        if (!isGrounded) return last.Down > Plunges ? new(Act.Fall, (int)(time * 9)) : new(Act.Leap, last.Down switch { < -12 => 0, < -3 => 1, < 6 => 2, _ => 3 });
        // As far as they went and no further, so that their feet stay where they put them.
        return Math.Abs(last.Across) switch
        {
            < Walks => new(Act.Stand, (int)(time * 5 + Math.Abs(id) * 0.7)),
            < Runs => new(Act.Walk, (int)Math.Floor(x * 1.9 * facing)),
            _ => new(Act.Run, (int)Math.Floor(x * 1.25 * facing)),
        };
    }

    private Seen Watch(int id, double x, double feet, double time)
    {
        if (_seen.Count > Many) _seen.Clear();
        if (!_seen.TryGetValue(id, out var last)) last = new(x, feet, time, 0, 0, null);
        else if (time - last.At is > Glance and var passed)
            // Nobody goes this far in a moment. They are somewhere else now.
            last = Math.Abs(x - last.X) > 8 ? new(x, feet, time, 0, 0, last.FellAt) : new(x, feet, time, (x - last.X) / passed, (feet - last.Feet) / passed, last.FellAt);
        return _seen[id] = last;
    }
}
