namespace Shadows.Core.Worlds;

/// <summary>
/// What can be seen from one point: every open square that a straight line comes to with nothing dark in its way, and the
/// face of whatever is in its way. What lies behind that face, or round a corner, is nobody's to know until they go and look.
/// </summary>
public sealed class Eyeshot
{
    /// <summary>Where in a square is looked for, across it and down it. A square can be seen in part.</summary>
    private static readonly double[] Points = [0.15, 0.85];

    private float[] _seen = [];
    private int _left, _top, _wide, _tall;

    /// <summary>How much of a square can be seen, from nothing to 1. Nothing outside of where was looked.</summary>
    public float this[int x, int row] => IsWithin(x, row) ? _seen[(row - _top) * _wide + x - _left] : 0;

    /// <summary>Looks all round, as far as the edges of a picture. Eyes that aren't in it see nothing of it.</summary>
    /// <param name="x">Where the eyes are, and <paramref name="row"/> with it. Whatever fills their own square is in nobody's way.</param>
    /// <param name="dark">Whether each square of the picture stops the eye, row by row from the top left.</param>
    public void Look(double x, double row, int left, int top, int wide, int tall, bool[] dark)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(dark.Length, wide * tall);
        (_left, _top, _wide, _tall) = (left, top, wide, tall);
        if (_seen.Length != wide * tall) _seen = new float[wide * tall];
        else Array.Clear(_seen);
        if (!IsWithin((int)Math.Floor(x), (int)Math.Floor(row))) return;
        for (var at = 0; at < _seen.Length; at++)
        {
            if (dark[at]) continue;
            var reached = 0;
            foreach (var across in Points)
                foreach (var down in Points)
                    if (Reaches(x, row, left + at % wide + across, top + at / wide + down, dark, left, top, wide)) reached++;
            _seen[at] = reached / (float)(Points.Length * Points.Length);
        }
        // Rock and walls show the side of them that is towards anything open that can be seen, corners and all.
        for (var at = 0; at < _seen.Length; at++)
        {
            if (!dark[at]) continue;
            var (ax, ay) = (at % wide, at / wide);
            for (var ny = Math.Max(0, ay - 1); ny <= Math.Min(tall - 1, ay + 1); ny++)
                for (var nx = Math.Max(0, ax - 1); nx <= Math.Min(wide - 1, ax + 1); nx++)
                    if (!dark[ny * wide + nx]) _seen[at] = Math.Max(_seen[at], _seen[ny * wide + nx]);
        }
    }

    /// <summary>Goes along a line from square to square, in the order it comes to them. Both ends are in the picture, so all of it is.</summary>
    private static bool Reaches(double fromX, double fromRow, double toX, double toRow, ReadOnlySpan<bool> dark, int left, int top, int wide)
    {
        var (x, row) = ((int)Math.Floor(fromX), (int)Math.Floor(fromRow));
        var (wayX, wayRow) = (Math.Sign(toX - fromX), Math.Sign(toRow - fromRow));
        // How much of the line is from one side of a square to the other, and how much is left before the next.
        var (eachX, eachRow) = (1 / Math.Abs(toX - fromX), 1 / Math.Abs(toRow - fromRow));
        var nextX = wayX == 0 ? double.PositiveInfinity : (wayX > 0 ? x + 1 - fromX : fromX - x) * eachX;
        var nextRow = wayRow == 0 ? double.PositiveInfinity : (wayRow > 0 ? row + 1 - fromRow : fromRow - row) * eachRow;
        var at = (row - top) * wide + x - left;
        for (var more = Math.Abs((int)Math.Floor(toX) - x) + Math.Abs((int)Math.Floor(toRow) - row); more > 0; more--)
        {
            if (nextX < nextRow)
            {
                at += wayX;
                nextX += eachX;
            }
            else
            {
                at += wayRow * wide;
                nextRow += eachRow;
            }
            if (dark[at]) return false;
        }
        return true;
    }

    private bool IsWithin(int x, int row) => x >= _left && x < _left + _wide && row >= _top && row < _top + _tall;
}
