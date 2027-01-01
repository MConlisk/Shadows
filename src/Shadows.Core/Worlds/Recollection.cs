using System.IO.Compression;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

/// <summary>One square of land as it was when somebody last saw it, in three bytes. All of them nothing is a square never seen.</summary>
public readonly record struct Glimpse
{
    private const int Seen = 0x80, Lit = 0x40, Indoors = 0x20, Under = 0x10, Crown = 0x07, Spare = 0x08;

    private readonly byte _how;

    private Glimpse(Tile tile, Fitting fitting, int how) => (Tile, Fitting, _how) = (tile, fitting, (byte)how);

    /// <summary>What filled it, whether or not that could move.</summary>
    public Tile Tile { get; }
    /// <summary>What was on the wall or the ground behind. Never wire, which nobody sees but with a cutter in hand.</summary>
    public Fitting Fitting { get; }

    public bool IsSeen => (_how & Seen) != 0;
    /// <summary>For a lamp, that it was burning.</summary>
    public bool IsLit => (_how & Lit) != 0;
    /// <summary>Under someone's roof.</summary>
    public bool IsIndoors => (_how & Indoors) != 0;
    /// <summary>Below the ground, with earth behind it and not the sky.</summary>
    public bool IsUnder => (_how & Under) != 0;
    /// <summary>The kind of tree whose top this was, if it was the top of one.</summary>
    public byte? Tree => (_how & Crown) is > 0 and var kind ? (byte)(kind - 1) : null;

    /// <param name="passing">What was on its way through the square, if anything was.</param>
    public static Glimpse Of(Column column, int row, bool isLit, Tile passing = Tile.Air)
    {
        ArgumentNullException.ThrowIfNull(column);
        var tile = column[row].IsOpen() && passing != Tile.Air ? passing : column[row];
        var how = Seen | (isLit ? Lit : 0) | (column.IsIndoors(row) ? Indoors : 0) | (row >= column.Surface ? Under : 0);
        if (column.HasCrownAt(row)) how |= column.TreeKind + 1;
        return new(tile, column.FittingAt(row).Wire(false), how);
    }

    /// <summary>The same place once whatever filled it is known to have gone.</summary>
    internal Glimpse Emptied => new(Tile.Air, Fitting, _how & ~Lit);

    internal void Write(Span<byte> to) => (to[0], to[1], to[2]) = ((byte)Tile, Fitting.Code, _how);

    /// <summary>Whether three bytes from a file are anything that could have been seen.</summary>
    internal static bool TryRead(ReadOnlySpan<byte> from, out Glimpse glimpse)
    {
        glimpse = new((Tile)from[0], new Fitting(from[1]), from[2]);
        if (glimpse == default) return true;
        return glimpse.IsSeen && Enum.IsDefined(glimpse.Tile) && (glimpse._how & Spare) == 0 && (glimpse._how & Crown) <= Trees.Kinds
            && !glimpse.Fitting.HasWire && (glimpse.Fitting.IsNothing || glimpse.Fitting.IsSound);
    }
}

/// <summary>
/// All that somebody has seen of the land, as they last saw it. What has been done to it since is news to them until they
/// look again. It is theirs, and kept on their own computer: no host is told, and none could tell them more by it.
/// </summary>
public sealed class Recollection
{
    /// <summary>Squares each way that are kept together.</summary>
    internal const int Side = 16;
    /// <summary>As many pieces as two whole dimensions have. It would take weeks to see that much.</summary>
    internal const int Most = 2 * (Land.Width / Side) * (Column.Height / Side);
    /// <summary>Dimensions last seen that are never forgotten to make room, however little of them was seen.</summary>
    internal const int Fresh = 64;
    private const uint Mark = 0x32524853; // "SHR2"

    /// <summary>What was seen of one dimension.</summary>
    private sealed class Place
    {
        public Dictionary<int, Glimpse[]> Pieces { get; } = [];
        /// <summary>The higher, the more lately anything of it was looked at.</summary>
        public long At { get; set; }
    }

    private readonly Dictionary<DimensionId, Place> _places = [];
    /// <summary>Where each thing that moves was last seen, by its number. Those are only good until the world is next opened, so they aren't kept.</summary>
    private readonly Dictionary<int, (DimensionId Id, (Spot Square, Tile Tile)[] At)> _movers = [];
    private readonly int _most;
    private long _clock;
    // Squares are looked at one below the other, so the next is nearly always in the same piece as the last.
    private (DimensionId Id, int Key, Glimpse[]? Piece) _last = (default, -1, null);

    public Recollection() : this(Most) { }

    internal Recollection(int most) => _most = most;

    /// <summary>Goes up whenever anything is remembered that wasn't, or is remembered differently.</summary>
    public int Changes { get; private set; }

    internal int Pieces { get; private set; }

    internal bool Knows(DimensionId id) => _places.ContainsKey(id);

    /// <summary>How a square was when it was last seen.</summary>
    public Glimpse this[DimensionId id, int x, int row] => row is >= 0 and < Column.Height && Piece(id, Land.Around(x), row) is { } piece ? piece[At(x, row)] : default;

    /// <summary>Takes a look at a square, and forgets how it was before.</summary>
    public void See(DimensionId id, int x, int row, Glimpse now)
    {
        if (row is < 0 or >= Column.Height || !now.IsSeen) return;
        x = Land.Around(x);
        if ((Piece(id, x, row) ?? Begin(id, x, row)) is var piece && piece[At(x, row)] == now) return;
        piece[At(x, row)] = now;
        Changes++;
    }

    /// <summary>
    /// Takes a look at something that moves. It can't be in two places, so it is no longer remembered where it was before,
    /// even if it was itself in the way of seeing that. The floor an elevator has risen from is like that.
    /// </summary>
    /// <param name="now">The squares it fills, of those that are in the picture.</param>
    /// <param name="isInPicture">Whether a column of its dimension is. Whatever was in one that isn't may still be there.</param>
    public void Follow(int number, DimensionId id, IReadOnlyList<(Spot Square, Tile Tile)> now, Func<int, bool> isInPicture)
    {
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(isInPicture);
        if (!_movers.TryGetValue(number, out var was) || was.Id != id)
        {
            _movers[number] = (id, [.. now]);
            return;
        }
        if (was.At.Length == now.Count)
        {
            var same = true;
            for (var n = 0; n < now.Count; n++) if (was.At[n] != now[n]) { same = false; break; }
            if (same) return;
        }
        var at = new List<(Spot Square, Tile Tile)>(now.Count + was.At.Length);
        for (var n = 0; n < now.Count; n++) at.Add(now[n]);
        foreach (var (square, tile) in was.At)
        {
            var still = false;
            for (var n = 0; n < now.Count; n++)
                if (now[n].Square.Row == square.Row && Land.Around(now[n].Square.X) == Land.Around(square.X)) { still = true; break; }
            if (still) continue;
            if (!isInPicture(square.X)) at.Add((square, tile));
            else if (this[id, square.X, square.Row] is { IsSeen: true } then && then.Tile == tile) See(id, square.X, square.Row, then.Emptied);
        }
        _movers[number] = (id, [.. at]);
    }

    public void Write(Stream to)
    {
        using var packed = new GZipStream(to, CompressionLevel.Fastest, leaveOpen: true);
        using var w = new BinaryWriter(packed);
        w.Write(Mark);
        w.Write(Land.Version);
        w.Write(_places.Count);
        Span<byte> bytes = stackalloc byte[Side * Side * 3];
        // Whichever was seen last goes last, and so is known to be so again.
        foreach (var (id, place) in _places.OrderBy(p => p.Value.At))
        {
            w.Write(id.Code);
            w.Write(place.Pieces.Count);
            foreach (var (key, piece) in place.Pieces)
            {
                w.Write((ushort)key);
                for (var n = 0; n < piece.Length; n++) piece[n].Write(bytes[(n * 3)..]);
                w.Write(bytes);
            }
        }
    }

    /// <summary>Reads what was kept. Throws <see cref="InvalidDataException"/>, and nothing else, if it can't be trusted.</summary>
    public static Recollection Read(Stream from)
    {
        try
        {
            using var unpacked = new GZipStream(from, CompressionMode.Decompress, leaveOpen: true);
            using var r = new BinaryReader(unpacked);
            Demand(r.ReadUInt32() == Mark && r.ReadInt32() == Land.Version);
            var all = new Recollection();
            var bytes = new byte[Side * Side * 3];
            var places = r.ReadInt32();
            Demand(places >= 0);
            for (; places > 0; places--)
            {
                var place = new Place { At = ++all._clock };
                Demand(all._places.TryAdd(new DimensionId(r.ReadUInt64()), place));
                var pieces = r.ReadInt32();
                Demand(pieces >= 0 && pieces <= Land.Width / Side * (Column.Height / Side));
                for (; pieces > 0; pieces--)
                {
                    int key = r.ReadUInt16();
                    r.BaseStream.ReadExactly(bytes);
                    var piece = new Glimpse[Side * Side];
                    for (var n = 0; n < piece.Length; n++) Demand(Glimpse.TryRead(bytes.AsSpan(n * 3), out piece[n]));
                    Demand(key < Land.Width / Side * (Column.Height / Side) && place.Pieces.TryAdd(key, piece) && ++all.Pieces <= Most);
                }
            }
            return all;
        }
        catch (Exception e) when (e is IOException or ArgumentException)
        {
            throw new InvalidDataException("What was remembered is damaged.", e);
        }

        static void Demand(bool isSound)
        {
            if (!isSound) throw new InvalidDataException("What was remembered is damaged.");
        }
    }

    private static int At(int x, int row) => (row & (Side - 1)) * Side + (x & (Side - 1));

    private Glimpse[]? Piece(DimensionId id, int x, int row)
    {
        var key = KeyOf(x, row);
        if (_last.Key == key && _last.Id == id) return _last.Piece;
        Glimpse[]? piece = null;
        if (_places.TryGetValue(id, out var place))
        {
            place.At = ++_clock;
            place.Pieces.TryGetValue(key, out piece);
        }
        _last = (id, key, piece);
        return piece;
    }

    private Glimpse[] Begin(DimensionId id, int x, int row)
    {
        if (Pieces >= _most) Forget(id);
        if (!_places.TryGetValue(id, out var place)) _places[id] = place = new Place { At = ++_clock };
        var piece = place.Pieces[KeyOf(x, row)] = new Glimpse[Side * Side];
        Pieces++;
        _last = (id, KeyOf(x, row), piece);
        return piece;
    }

    /// <summary>
    /// Makes room. A walk through shadow leaves a little of each of hundreds of dimensions behind it, and nobody is likely to
    /// come back to any one of those, so whichever least was seen of goes first, and the oldest of any that are alike.
    /// </summary>
    private void Forget(DimensionId here)
    {
        var old = _places.Where(p => p.Key != here).OrderBy(p => p.Value.At).ToArray();
        if (old.Length == 0) return;
        var least = old.Length > Fresh ? old.SkipLast(Fresh).MinBy(p => p.Value.Pieces.Count) : old[0];
        _places.Remove(least.Key);
        Pieces -= least.Value.Pieces.Count;
    }

    private static int KeyOf(int x, int row) => x / Side * (Column.Height / Side) + row / Side;
}
