using Shadows.Core.Dimensions;
using Shadows.Core.Worlds;

namespace Shadows.Core.Play;

/// <summary>Everything a curtain knows, so one computer can tell another. The stamps run from west to east.</summary>
/// <param name="Run">Columns gone to the right since the held dial last clicked. To the left, it is less than 0.</param>
public sealed record CurtainState(int Centre, int Run, Dial? Held, DimensionId Heading, bool HeldByClaim, IReadOnlyList<DimensionId> Stamps);

/// <summary>
/// Which dimension each column in sight belongs to. This is walking in shadow, and it is all one rule: nothing
/// changes while you look at it. A column is settled the moment it comes into sight and keeps its dimension until
/// it is out of sight again, so the world only ever changes past the edge of what you can see.
///
/// One dial turns at a time, and where you walk is what turns it: counterclockwise as you go right, and clockwise as you
/// go left. So going back the way you came takes you back to where you were, and pacing up and down goes nowhere.
///
/// The one exception is claimed land, which is never split. If the border between two dimensions would fall inside a
/// claim it waits, and falls at the claim's far edge instead. So the only way into a claim is over its border, on foot.
/// </summary>
public sealed class Curtain
{
    /// <summary>
    /// Columns in sight on either side. It is a rule and not a screen size: if a wider monitor saw further,
    /// it would also have to walk further to shift.
    /// </summary>
    public const int Reach = 48;

    /// <summary>Columns to walk with a dial held, to turn it one notch.</summary>
    public const int ColumnsPerClick = 12;

    /// <summary>Every column in sight, and the one underfoot.</summary>
    public const int Span = 2 * Reach + 1;
    private readonly DimensionId[] _stamps = new DimensionId[Span];
    private readonly ClaimBook _claims;
    private int _centre;
    private int _run;
    private Dial? _held;

    public Curtain(DimensionId start, int centre, ClaimBook claims)
    {
        _claims = claims;
        Heading = start;
        _centre = centre;
        Array.Fill(_stamps, start);
    }

    /// <summary>The dimension waiting past the edge of sight. Keep walking and this is where you arrive.</summary>
    public DimensionId Heading { get; private set; }

    /// <summary>How far the held dial has come toward its next notch: up to 1 going clockwise, and down to -1 going the other way.</summary>
    public float TowardNext => -_run / (float)ColumnsPerClick;

    /// <summary>A claim kept its land whole the last time you moved, so what lies ahead isn't yet where you are heading.</summary>
    public bool HeldByClaim { get; private set; }

    public CurtainState State
    {
        get => new(_centre, _run, _held, Heading, HeldByClaim, [.. Enumerable.Range(_centre - Reach, Span).Select(x => _stamps[Slot(x)])]);
        internal set
        {
            (_centre, _run, _held, Heading, HeldByClaim) = (value.Centre, value.Run, value.Held, value.Heading, value.HeldByClaim);
            for (var n = 0; n < Span; n++) _stamps[Slot(_centre - Reach + n)] = value.Stamps[n];
        }
    }

    /// <summary>One number that differs if anything about the curtain does.</summary>
    public ulong Fingerprint
    {
        get
        {
            var print = 14695981039346656037UL;
            void Mix(ulong v) => print = unchecked((print ^ v) * 1099511628211UL);
            Mix((ulong)(uint)_centre);
            Mix((ulong)(uint)_run);
            Mix(_held is { } dial ? (ulong)dial + 1 : 0);
            Mix(Heading.Code);
            foreach (var stamp in _stamps) Mix(stamp.Code);
            return print;
        }
    }

    /// <summary>Every dimension some of you can see, and the one ahead.</summary>
    public IEnumerable<DimensionId> InView => _stamps.Append(Heading).Distinct();

    /// <summary>Wakes up somewhere else entirely.</summary>
    internal void Jump(DimensionId to, int centre)
    {
        (Heading, _centre, _run, _held, HeldByClaim) = (to, centre, 0, null, false);
        Array.Fill(_stamps, to);
    }

    /// <summary>All you can see is one dimension.</summary>
    public bool IsWhole => Array.TrueForAll(_stamps, s => s == Heading);

    public DimensionId At(int x) => Math.Abs((long)x - _centre) <= Reach ? _stamps[Slot(x)] : Heading;

    /// <summary>Moves the window to a new centre, settling each column that comes into sight on the way.</summary>
    /// <param name="turning">The dial being held, or null to stay in one dimension.</param>
    public void Follow(int centre, Dial? turning)
    {
        if (turning != _held) (_held, _run) = (turning, 0);
        while (_centre != centre)
        {
            var way = Math.Sign(centre - _centre);
            _centre += way;
            if (turning is { } dial && Math.Abs(_run += way) >= ColumnsPerClick)
            {
                Heading = Heading.Turn(dial, -way);
                _run = 0;
            }
            var edge = _centre + way * Reach;
            var beside = _stamps[Slot(edge - way)];
            HeldByClaim = _claims.Cuts(beside, edge - way, Heading, edge);
            _stamps[Slot(edge)] = HeldByClaim ? beside : Heading;
        }
    }

    private static int Slot(int x)
    {
        var m = x % Span;
        return m < 0 ? m + Span : m;
    }
}
