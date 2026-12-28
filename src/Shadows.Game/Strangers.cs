using Shadows.Core.Dimensions;
using Shadows.Core.Generation;
using Shadows.Core.Play;
using Shadows.Core.Worlds;

namespace Shadows.Game;

/// <summary>Whoever else is out there. The network will be one of these.</summary>
internal interface IStrangers
{
    void Step(double dt);
    IReadOnlyList<Stranger> Everyone { get; }
}

/// <summary>
/// Stand-ins for other players until there is a network: four walkers, one to four clicks away along different dials,
/// each really walking the land of their own dimension.
/// </summary>
internal sealed class PracticeStrangers : IStrangers
{
    private static readonly (string Name, Dial Dial, int Clicks)[] Cast =
        [("one click", Dial.Grass, 1), ("two clicks", Dial.Light, 2), ("three clicks", Dial.Hills, 3), ("four clicks", Dial.Stone, 4)];

    private readonly (Journey Journey, double Home)[] _walkers;
    private readonly bool[] _pushing = new bool[Cast.Length];
    private double _time;

    public PracticeStrangers(DimensionId round, int x)
    {
        var lands = new Lands(new Land(1), new EditBook());
        var claims = new ClaimBook();
        _walkers = [.. Cast.Select((c, n) =>
        {
            var clicks = round[c.Dial] + c.Clicks < DimensionId.Notches ? c.Clicks : -c.Clicks;
            var at = x + (n - 1.5) * 9;
            return (new Journey(c.Name, lands, claims, round.Turn(c.Dial, clicks), (int)at), at);
        })];
    }

    public IReadOnlyList<Stranger> Everyone => [.. _walkers.Select(w => new Stranger(w.Journey.Name, w.Journey.Here, w.Journey.Body.X, w.Journey.Body.Feet, w.Journey.Body.Facing))];

    public void Step(double dt)
    {
        _time += dt;
        for (var n = 0; n < _walkers.Length; n++)
        {
            var (journey, home) = _walkers[n];
            var goal = home + 7 * Math.Sin(_time * 0.35 + n * 1.7);
            var off = goal - journey.Body.X;
            var walk = Math.Abs(off) < 0.4 ? 0 : (float)Math.Clamp(off, -0.45, 0.45);
            // Hop when something is in the way: still not moving, a step after starting to walk.
            var blocked = _pushing[n] && walk != 0 && journey.Body.SpeedX == 0;
            journey.Step(new Intent { Walk = walk, Jump = blocked || journey.Body.SpeedY < 0 }, dt);
            _pushing[n] = walk != 0;
        }
    }
}
