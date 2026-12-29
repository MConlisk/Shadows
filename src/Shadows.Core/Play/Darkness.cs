using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>What is kept of the darkness while nobody is playing.</summary>
internal readonly record struct DarknessState(double Reach, double Health)
{
    public bool IsSound => Reach is >= Blight.Cleared and <= Blight.Most && Health is >= 0 and <= 1;
}

/// <summary>
/// The one darkness there is for the whole world, and what everyone in it is trying to stop. All the time anyone is playing
/// its corruption spreads toward the town. Its heart hangs in the dimension opposite the town's: hurting that drives the
/// corruption back, and whoever stops it has ended it for good.
/// </summary>
internal sealed class Darkness(Lands lands, Random random)
{
    /// <summary>Seconds of play for it to spread one click. It has the town after 96 of them, which makes 24 hours.</summary>
    public const double PerClick = 15 * 60;
    /// <summary>Clicks it is driven back by losing as much health as it ever has.</summary>
    public const double DrivenBack = 24;
    /// <summary>Clicks a second it draws back once its heart has stopped.</summary>
    public const double Withdraws = 16;
    /// <summary>What it can take.</summary>
    public const double Hardiness = 6000;
    /// <summary>Health a second that land takes from whoever is on it, out of the light of any lamp, once every piece of it is corrupted.</summary>
    public const double Wither = 2;
    private const double Bolt = 55, Touch = 24;

    /// <summary>Columns off that it notices somebody, and that it will go from its root.</summary>
    private const double Notices = 44, Roams = 40;
    /// <summary>Squares over the ground, where it can't be reached and where it can.</summary>
    private const double High = 11, Low = Heart.Radius + 0.6;
    private const double Forgets = 5, Mends = 1 / 240.0, Speed = 8, Sinks = 14;
    /// <summary>Bursts of lightning before it is spent.</summary>
    private const int Bursts = 3;
    private static readonly Build Round = new(Heart.Radius * 0.9, Heart.Radius * 1.8, 0, 0, 0);

    private double _health = 1, _left, _unseen, _sinceHurt = 100;
    private int _bursts;
    private int[] _marks = [];

    private Blight Blight => lands.Blight;

    public Mood Mood { get; private set; }
    public double X { get; private set; }
    public double Row { get; private set; } = double.NaN;
    /// <summary>Everyone who has hurt it since it last beat undisturbed.</summary>
    public HashSet<string> HurtBy { get; } = new(StringComparer.Ordinal);
    public Heart? Heart => Mood == Mood.Gone || double.IsNaN(Row) ? null : new(X, Row, Mood, (float)_health, _marks);
    public Body Body => new(X, Row + Round.Height / 2, Round);

    public DarknessState State
    {
        get => new(Blight.Reach, _health);
        set
        {
            (Blight.Reach, _health) = (value.Reach, value.Health);
            (Mood, Row) = (value.Health <= 0 ? Mood.Gone : Mood.Asleep, double.NaN);
        }
    }

    public void Step(IReadOnlyCollection<Journey> people, double dt)
    {
        if (people.Count == 0) return;
        if (Mood == Mood.Gone)
        {
            Blight.Reach -= Withdraws * dt;
            return;
        }
        Blight.Reach += dt / PerClick;
        if (double.IsNaN(Row)) (X, Row) = (Blight.Root + 0.5, GroundUnder(Blight.Root) - High);
        _sinceHurt += dt;
        var near = people.Where(p => p.Fallen <= 0 && p.Here == DimensionId.Bottom && Math.Abs(Land.Between(X, p.Body.X)) < Notices).OrderBy(p => Math.Abs(Land.Between(X, p.Body.X))).ToArray();
        Live(near, dt);
        if (Mood == Mood.Spent) return;
        var round = Body;
        foreach (var person in near) if (round.Touches(person.Body)) person.Hurt(Touch, Land.Between(X, person.Body.X) < 0 ? -1 : 1, new Foe());
    }

    /// <summary>Takes a blow. Returns whether that was the end of it.</summary>
    public bool Hurt(double by, string who)
    {
        if (Mood == Mood.Gone) return false;
        var share = Math.Min(_health, by / Hardiness);
        (_health, _sinceHurt) = (_health - share, 0);
        HurtBy.Add(who);
        Blight.Reach = Math.Max(0, Blight.Reach - share * DrivenBack);
        if (_health > 0) return false;
        (_health, _marks, Mood) = (0, [], Mood.Gone);
        return true;
    }

    private void Live(Journey[] near, double dt)
    {
        _unseen = near.Length > 0 ? 0 : _unseen + dt;
        _left -= dt;
        if (_unseen > Forgets || (Mood == Mood.Asleep && near.Length == 0))
        {
            (Mood, _marks) = (Mood.Asleep, []);
            Go(Blight.Root + 0.5, High, dt);
            if (_sinceHurt <= 20 || _health >= 1) return;
            if ((_health = Math.Min(1, _health + Mends * dt)) >= 1) HurtBy.Clear();
            return;
        }
        // The worse it has been hurt, the less time it gives them.
        var pace = 0.65 + 0.35 * _health;
        switch (Mood)
        {
            case Mood.Asleep: Turn(Mood.Stalking, 2.5); break;
            case Mood.Stalking:
                if (near.Length > 0) Go(near[0].Body.X, High, dt);
                if (_left <= 0 && near.Length > 0)
                {
                    _marks = Marks(near);
                    Turn(Mood.Gathering, 1.1 * pace);
                }
                break;
            case Mood.Gathering:
                if (_left > 0) break;
                Turn(Mood.Striking, 0.3);
                Strike(near);
                break;
            case Mood.Striking:
                if (_left > 0) break;
                _marks = [];
                var isSpent = ++_bursts >= Bursts;
                if (isSpent) _bursts = 0;
                Turn(isSpent ? Mood.Spent : Mood.Stalking, isSpent ? 5 : 1.3 * pace);
                break;
            case Mood.Spent:
                Go(X, Low, dt);
                if (_left <= 0) Turn(Mood.Stalking, 2 * pace);
                break;
        }
    }

    private void Turn(Mood mood, double seconds) => (Mood, _left) = (mood, seconds);

    /// <summary>Drifts toward somewhere over the ground, never far from its root.</summary>
    private void Go(double x, double over, double dt)
    {
        var way = Land.Between(X, Blight.Root + 0.5 + Math.Clamp(Land.Between(Blight.Root + 0.5, x), -Roams, Roams));
        X += Math.Clamp(way * 1.5, -Speed, Speed) * dt;
        var down = GroundUnder((int)Math.Floor(X)) - over - Row;
        Row += Math.Clamp(down * 3, -Sinks, Sinks) * dt;
    }

    /// <summary>The highest ground under it, so that it never hangs in a hillside.</summary>
    private int GroundUnder(int x) => Enumerable.Range(x - 3, 7).Min(c => lands.GroundAt(DimensionId.Bottom, c));

    /// <summary>One where each of the nearest stands, and more round about them, the more the worse it has been hurt.</summary>
    private int[] Marks(Journey[] near)
    {
        var marks = near.Take(6).Select(p => p.Body.Column).ToList();
        for (var n = _health > 0.66 ? 2 : _health > 0.33 ? 4 : 6; n > 0; n--) marks.Add(near[random.Next(near.Length)].Body.Column + (random.Next(2) * 2 - 1) * random.Next(4, 15));
        return [.. marks.Distinct().Take(Heart.MostMarks)];
    }

    /// <summary>Lightning comes down in every marked column, as far as the first thing in its way.</summary>
    private void Strike(Journey[] near)
    {
        foreach (var mark in _marks)
        {
            var end = Heart.EndOf(c => lands.At(DimensionId.Bottom, c), mark, Row);
            foreach (var person in near)
                if (Land.Between(mark + 0.5, person.Body.X) is var off && Math.Abs(off) < Heart.Scorch && end >= person.Body.Feet - person.Body.Build.Height)
                    person.Hurt(Bolt, off < 0 ? -1 : 1, new Foe());
        }
    }
}
