using System.Buffers.Binary;
using Shadows.Core.Dimensions;
using Shadows.Core.Generation;

namespace Shadows.Core.Worlds;

/// <summary>
/// Every square anyone has changed. Land itself is never saved, because it can always be made again; only the
/// differences are. An untouched dimension costs nothing, which is the only way to have 281 trillion of them.
/// </summary>
public sealed class EditBook
{
    /// <summary>Columns to a stretch, for finding which dimensions have been touched near a place.</summary>
    private const int Stretch = 64;

    /// <summary>What has been changed in one dimension, by column and then by row.</summary>
    private sealed class Page
    {
        public Dictionary<int, Dictionary<int, Tile>> Tiles { get; } = [];
        public Dictionary<int, Dictionary<int, Fitting>> Fittings { get; } = [];
        /// <summary>Squares that the corruption has had once already, by column.</summary>
        public Dictionary<int, HashSet<int>> Worn { get; } = [];
        /// <summary>Whatever it has had more often than that.</summary>
        public List<Relic> Relics { get; } = [];

        public void Renew(int x, int row)
        {
            if (Worn.TryGetValue(x, out var column) && column.Remove(row) && column.Count == 0) Worn.Remove(x);
        }
    }

    private readonly Dictionary<DimensionId, Page> _pages = [];
    private readonly Dictionary<int, HashSet<DimensionId>> _byStretch = [];

    public IReadOnlyCollection<DimensionId> Touched => _pages.Keys;

    /// <summary>Goes up whenever anything here does.</summary>
    internal int Changes { get; private set; }

    public int CountIn(DimensionId id) => _pages.TryGetValue(id, out var page) ? page.Tiles.Values.Sum(c => c.Count) : 0;

    public void Record(DimensionId id, int x, int row, Tile tile)
    {
        CheckRow(row);
        x = Land.Around(x);
        var page = Open(id, x);
        if (!page.Tiles.TryGetValue(x, out var column)) page.Tiles[x] = column = [];
        column[row] = tile;
        // Whatever it was before, this is new.
        page.Renew(x, row);
    }

    /// <summary>Lets a square be as the land made it.</summary>
    internal void Clear(DimensionId id, Spot at)
    {
        var x = Land.Around(at.X);
        if (!_pages.TryGetValue(id, out var page) || !page.Tiles.TryGetValue(x, out var column) || !column.Remove(at.Row)) return;
        Changes++;
        if (column.Count == 0) page.Tiles.Remove(x);
        page.Renew(x, at.Row);
    }

    /// <summary>The corruption has had what stands in a square.</summary>
    internal void Wear(DimensionId id, Spot at)
    {
        if (At(id, at.X, at.Row) is null) return;
        var page = Open(id, Land.Around(at.X));
        if (!page.Worn.TryGetValue(Land.Around(at.X), out var column)) page.Worn[Land.Around(at.X)] = column = [];
        column.Add(at.Row);
    }

    /// <summary>Somebody has put a square right again.</summary>
    internal void Renew(DimensionId id, Spot at)
    {
        Changes++;
        if (_pages.TryGetValue(id, out var page)) page.Renew(Land.Around(at.X), at.Row);
    }

    internal bool HasWorn(DimensionId id) => _pages.TryGetValue(id, out var page) && page.Worn.Count > 0;

    internal bool IsWorn(DimensionId id, int x, int row) => _pages.TryGetValue(id, out var page) && page.Worn.TryGetValue(Land.Around(x), out var column) && column.Contains(row);

    /// <summary>What is left of everything here that no longer stands.</summary>
    internal IReadOnlyList<Relic> RelicsIn(DimensionId id) => _pages.TryGetValue(id, out var page) ? page.Relics : [];

    internal void Add(DimensionId id, Relic relic)
    {
        // Both ends of it may be on stretches where nothing else is.
        foreach (var x in relic.Squares.Select(s => s.At.X / Stretch).Distinct()) Open(id, x * Stretch);
        _pages[id].Relics.Add(relic);
    }

    internal void Remove(DimensionId id, Relic relic)
    {
        Changes++;
        if (_pages.TryGetValue(id, out var page)) page.Relics.Remove(relic);
    }

    /// <summary>Puts something on the wall of a square, or takes the last of it away.</summary>
    public void Fit(DimensionId id, int x, int row, Fitting fitting)
    {
        CheckRow(row);
        x = Land.Around(x);
        var page = Open(id, x);
        if (!page.Fittings.TryGetValue(x, out var column)) page.Fittings[x] = column = [];
        if (!fitting.IsNothing) column[row] = fitting;
        else if (column.Remove(row) && column.Count == 0) page.Fittings.Remove(x);
    }

    /// <summary>Forgets one dimension. A visitor does this with dimensions they have left far behind.</summary>
    internal void Drop(DimensionId id)
    {
        if (!_pages.Remove(id)) return;
        Changes++;
        foreach (var here in _byStretch.Values) here.Remove(id);
    }

    /// <summary>What somebody last left at a square, or null if nobody has touched it.</summary>
    internal Tile? At(DimensionId id, int x, int row) =>
        _pages.TryGetValue(id, out var page) && page.Tiles.TryGetValue(Land.Around(x), out var column) && column.TryGetValue(row, out var tile) ? tile : null;

    internal Fitting FittingAt(DimensionId id, int x, int row) =>
        _pages.TryGetValue(id, out var page) && page.Fittings.TryGetValue(Land.Around(x), out var column) ? column.GetValueOrDefault(row) : default;

    internal IEnumerable<(int X, int Row, Tile Tile)> In(DimensionId id) =>
        _pages.TryGetValue(id, out var page) ? page.Tiles.SelectMany(c => c.Value.Select(e => (c.Key, e.Key, e.Value))) : [];

    internal IEnumerable<(int X, int Row, Fitting Fitting)> FittingsIn(DimensionId id) =>
        _pages.TryGetValue(id, out var page) ? page.Fittings.SelectMany(c => c.Value.Select(e => (c.Key, e.Key, e.Value))) : [];

    /// <summary>Every dimension changed anywhere within some distance of a column, and perhaps a few a little beyond.</summary>
    internal IEnumerable<DimensionId> TouchedNear(int x, int within)
    {
        var (from, to) = (Land.Around(x - within) / Stretch, Land.Around(x + within) / Stretch);
        for (var s = from; ; s = (s + 1) % (Land.Width / Stretch))
        {
            if (_byStretch.TryGetValue(s, out var here)) foreach (var id in here) yield return id;
            if (s == to) yield break;
        }
    }

    /// <summary>Puts back everything that was changed in one freshly made column.</summary>
    internal void Restore(Column column)
    {
        if (!_pages.TryGetValue(column.Dimension, out var page)) return;
        if (page.Tiles.TryGetValue(column.X, out var changes)) foreach (var (row, tile) in changes) column.SetPlaced(row, tile);
        if (page.Worn.TryGetValue(column.X, out var worn)) foreach (var row in worn) column.SetWorn(row);
        if (page.Fittings.TryGetValue(column.X, out var fittings)) foreach (var (row, fitting) in fittings) column.Fit(row, fitting);
    }

    private Page Open(DimensionId id, int x)
    {
        // Whoever asks for a page is about to write on it.
        Changes++;
        if (!_pages.TryGetValue(id, out var page)) _pages[id] = page = new Page();
        if (!_byStretch.TryGetValue(x / Stretch, out var here)) _byStretch[x / Stretch] = here = [];
        here.Add(id);
        return page;
    }

    private static void CheckRow(int row)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, Column.Height);
    }

    private const int HeaderSize = 8;
    private const int EntrySize = 5;
    /// <summary>Set in the row of a square that is worn.</summary>
    private const int Worn = 0x8000;
    private const uint Mark = 0x57444853; // "SHDW"

    /// <summary>
    /// One dimension's changes as bytes, for a file or a network message: every square first, then what is on the walls, and
    /// then what is left of whatever has worn down. Machines that ran on any of that are left out.
    /// </summary>
    public byte[] Pack(DimensionId id)
    {
        var changes = In(id).OrderBy(e => (e.X, e.Row)).Select(e => (e.X, e.Row | (IsWorn(id, e.X, e.Row) ? Worn : 0), (byte)e.Tile)).ToArray();
        var fittings = FittingsIn(id).OrderBy(e => (e.X, e.Row)).Select(e => (e.X, e.Row, e.Fitting.Code)).ToArray();
        var relics = RelicsIn(id);
        var bytes = new byte[HeaderSize + 12 + (changes.Length + fittings.Length + relics.Sum(r => r.Squares.Count + r.Fittings.Count)) * EntrySize + relics.Count * 9];
        var span = bytes.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(span, Mark);
        BinaryPrimitives.WriteInt32LittleEndian(span[4..], Land.Version);
        span = WriteEntries(WriteEntries(span[8..], changes), fittings);
        BinaryPrimitives.WriteInt32LittleEndian(span, relics.Count);
        span = span[4..];
        foreach (var relic in relics)
        {
            span[0] = (byte)relic.Step;
            span = WriteEntries(span[1..], [.. relic.Squares.Select(s => (s.At.X, s.At.Row, (byte)s.Tile))]);
            span = WriteEntries(span, [.. relic.Fittings.Select(f => (f.At.X, f.At.Row, f.Fitting.Code))]);
        }
        return bytes;
    }

    /// <summary>Reads what <see cref="Pack"/> wrote into a dimension nobody has touched. Returns false, and changes nothing, if the bytes aren't sound.</summary>
    public bool TryUnpack(DimensionId id, ReadOnlySpan<byte> bytes)
    {
        if (_pages.ContainsKey(id)) return false;
        if (bytes.Length < HeaderSize || BinaryPrimitives.ReadUInt32LittleEndian(bytes) != Mark) return false;
        if (BinaryPrimitives.ReadInt32LittleEndian(bytes[4..]) != Land.Version) return false;
        bytes = bytes[8..];
        if (!TryReadEntries(ref bytes, IsTile, out var changes, canBeWorn: true) || !TryReadEntries(ref bytes, IsFitting, out var fittings)) return false;
        if (bytes.Length < 4 || BinaryPrimitives.ReadInt32LittleEndian(bytes) is var count && (count < 0 || count > bytes.Length)) return false;
        var relics = new List<Relic>();
        for (bytes = bytes[4..]; relics.Count < count;)
        {
            if (bytes.Length == 0) return false;
            var step = bytes[0];
            bytes = bytes[1..];
            if (!TryReadEntries(ref bytes, IsTile, out var squares) || !TryReadEntries(ref bytes, IsFitting, out var walls)) return false;
            var relic = new Relic(step, [.. squares.Select(s => (new Spot(s.X, s.Row), (Tile)s.Code))], [.. walls.Select(f => (new Spot(f.X, f.Row), new Fitting(f.Code)))]);
            if (!relic.IsSound) return false;
            relics.Add(relic);
        }
        if (bytes.Length > 0) return false;

        foreach (var (x, row, code) in changes)
        {
            Record(id, x, row & ~Worn, (Tile)code);
            if ((row & Worn) != 0) Wear(id, new(x, row & ~Worn));
        }
        foreach (var (x, row, code) in fittings) Fit(id, x, row, new Fitting(code));
        foreach (var relic in relics) Add(id, relic);
        return true;

        static bool IsTile(byte code) => Enum.IsDefined((Tile)code);
        static bool IsFitting(byte code) => new Fitting(code).IsSound;
    }

    /// <summary>How many there are, and then each.</summary>
    private static Span<byte> WriteEntries(Span<byte> to, IReadOnlyCollection<(int X, int Row, byte Code)> entries)
    {
        BinaryPrimitives.WriteInt32LittleEndian(to, entries.Count);
        to = to[4..];
        foreach (var (x, row, code) in entries)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(to, (ushort)x);
            BinaryPrimitives.WriteUInt16LittleEndian(to[2..], (ushort)row);
            to[4] = code;
            to = to[EntrySize..];
        }
        return to;
    }

    private static bool TryReadEntries(ref ReadOnlySpan<byte> from, Func<byte, bool> isSound, out List<(int X, int Row, byte Code)> entries, bool canBeWorn = false)
    {
        entries = [];
        if (from.Length < 4 || BinaryPrimitives.ReadInt32LittleEndian(from) is var count && (count < 0 || (from.Length - 4) / EntrySize < count)) return false;
        entries.Capacity = count;
        for (from = from[4..]; entries.Count < count; from = from[EntrySize..])
        {
            var (x, row) = (BinaryPrimitives.ReadUInt16LittleEndian(from), BinaryPrimitives.ReadUInt16LittleEndian(from[2..]));
            if (x >= Land.Width || (canBeWorn ? row & ~Worn : row) >= Column.Height || !isSound(from[4])) return false;
            entries.Add((x, row, from[4]));
        }
        return true;
    }
}
