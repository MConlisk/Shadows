using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>What can come through the air at somebody. Sent as a byte.</summary>
public enum MissileKind : byte
{
    /// <summary>Out of a wall, straight and level.</summary>
    Dart,
    /// <summary>From a bow, and it drops as it goes.</summary>
    Arrow,
    /// <summary>Down from a ceiling.</summary>
    Rock,
    /// <summary>From a ghast. It is slow, and goes on the way it was thrown.</summary>
    ColdFire,
}

/// <summary>Something that is in the air, and which way it is going, in squares a second.</summary>
public sealed record Flight(int Id, MissileKind Kind, DimensionId Dimension, double X, double Row, double SpeedX, double SpeedY);

/// <summary>
/// Everything in the air. It goes on until it hits something: whoever is first in its way, or whatever is solid. None of
/// it can be steered or called back, so anyone who sees it coming can get out of the way.
/// </summary>
internal sealed class Missiles(Lands lands)
{
    /// <summary>In squares a second, for each second. Arrows are aimed with this in mind (<see cref="Aim"/>).</summary>
    private const double Drop = 20, Fall = 62;
    private const double Longest = 4, Stride = 0.35;
    /// <summary>How near its middle has to come to somebody.</summary>
    private const double Girth = 0.12, GirthOfRock = 0.5, GirthOfFire = 0.35;

    private readonly List<Missile> _all = [];
    private int _lastId;

    private sealed class Missile(int id, MissileKind kind, DimensionId dimension, double x, double row, double speedX, double speedY, double harm, Foe from)
    {
        public int Id => id;
        public MissileKind Kind => kind;
        public DimensionId Dimension => dimension;
        public double X { get; set; } = x;
        public double Row { get; set; } = row;
        public double SpeedX => speedX;
        public double SpeedY { get; set; } = speedY;
        public double Harm => harm;
        public Foe From => from;
        public double Lasted { get; set; }
        public bool IsSpent { get; set; }
    }

    public IEnumerable<Flight> All => _all.Count == 0 ? Array.Empty<Flight>() : _all.Select(m => new Flight(m.Id, m.Kind, m.Dimension, m.X, m.Row, m.SpeedX, m.SpeedY));

    public void Launch(MissileKind kind, DimensionId id, double x, double row, double speedX, double speedY, double harm, Foe from) =>
        _all.Add(new Missile(++_lastId, kind, id, x, row, speedX, speedY, harm, from));

    /// <summary>How fast up or down an arrow has to start out to come to somewhere, going so fast along.</summary>
    public static double Aim(double dx, double dy, double speed)
    {
        var time = Math.Max(0.05, Math.Abs(dx) / speed);
        return dy / time - Drop * time / 2;
    }

    public void Clear() => _all.Clear();

    public void Step(IReadOnlyCollection<Journey> people, double dt)
    {
        foreach (var missile in _all) Fly(missile, people, dt);
        _all.RemoveAll(m => m.IsSpent);
    }

    private void Fly(Missile m, IReadOnlyCollection<Journey> people, double dt)
    {
        m.SpeedY += m.Kind switch { MissileKind.Arrow => Drop, MissileKind.Rock => Fall, _ => 0 } * dt;
        var (dx, dy) = (m.SpeedX * dt, m.SpeedY * dt);
        var steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy)) / Stride));
        for (var n = 0; n < steps && !m.IsSpent; n++)
        {
            (m.X, m.Row) = (m.X + dx / steps, m.Row + dy / steps);
            // What is thrown at the town never gets there.
            m.IsSpent = m.Row is < 1 or >= Column.Height || lands.Town.Covers(m.Dimension, (int)Math.Floor(m.X)) || lands.At(m.Dimension, (int)Math.Floor(m.X))[(int)Math.Floor(m.Row)].IsSolid();
            if (m.IsSpent) return;
            var girth = m.Kind switch { MissileKind.Rock => GirthOfRock, MissileKind.ColdFire => GirthOfFire, _ => Girth };
            foreach (var person in people)
            {
                var body = person.Body;
                if (person.Here != m.Dimension || person.Fallen > 0 || Math.Abs(Land.Between(m.X, body.X)) > body.Build.HalfWidth + girth || m.Row < body.Feet - body.Build.Height - girth || m.Row > body.Feet + girth) continue;
                person.Hurt(m.Harm, Math.Abs(m.SpeedX) < 1 ? Land.Between(m.X, body.X) < 0 ? -1 : 1 : Math.Sign(m.SpeedX), m.From);
                m.IsSpent = true;
                return;
            }
        }
        m.IsSpent = (m.Lasted += dt) > Longest;
    }
}
