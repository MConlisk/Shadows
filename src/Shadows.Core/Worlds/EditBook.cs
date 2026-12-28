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

    private const int HeaderSize = 12;
    private const int EntrySize = 5;
    private const uint Mark = 0x57444853; // "SHDW"

    /// <summary>
    /// One dimension's changes as bytes, for a file or a network message. What is on the walls comes after everything
    /// else, with how many of those there are first, and is left out if there is none. So pages from before there was
    /// anything to put on a wall read as they always did.
    /// </summary>
    public byte[] Pack(DimensionId id)
    {
        var changes = In(id).OrderBy(e => (e.X, e.Row)).Select(e => (e.X, e.Row, (byte)e.Tile)).ToArray();
        var fittings = FittingsIn(id).OrderBy(e => (e.X, e.Row)).Select(e => (e.X, e.Row, e.Fitting.Code)).ToArray();
        var bytes = new byte[HeaderSize + changes.Length * EntrySize + (fittings.Length == 0 ? 0 : 4 + fittings.Length * EntrySize)];
        var span = bytes.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(span, Mark);
        BinaryPrimitives.WriteInt32LittleEndian(span[4..], Land.Version);
        BinaryPrimitives.WriteInt32LittleEndian(span[8..], changes.Length);
        span = WriteEntries(span[HeaderSize..], changes);
        if (fittings.Length == 0) return bytes;
        BinaryPrimitives.WriteInt32LittleEndian(span, fittings.Length);
        WriteEntries(span[4..], fittings);
        return bytes;
    }

    /// <summary>Reads what <see cref="Pack"/> wrote into a dimension nobody has touched. Returns false, and changes nothing, if the bytes aren't sound.</summary>
    public bool TryUnpack(DimensionId id, ReadOnlySpan<byte> bytes)
    {
        if (_pages.ContainsKey(id)) return false;
        if (bytes.Length < HeaderSize || BinaryPrimitives.ReadUInt32LittleEndian(bytes) != Mark) return false;
        if (BinaryPrimitives.ReadInt32LittleEndian(bytes[4..]) != Land.Version) return false;
        bytes = bytes[8..];
        if (!TryReadEntries(ref bytes, code => Enum.IsDefined((Tile)code), out var changes)) return false;
        List<(int X, int Row, byte Code)> fittings = [];
        if (bytes.Length > 0 && (!TryReadEntries(ref bytes, code => new Fitting(code).IsSound, out fittings) || fittings.Count == 0 || bytes.Length > 0)) return false;

        foreach (var (x, row, code) in changes) Record(id, x, row, (Tile)code);
        foreach (var (x, row, code) in fittings) Fit(id, x, row, new Fitting(code));
        return true;
    }

    private static Span<byte> WriteEntries(Span<byte> to, ReadOnlySpan<(int X, int Row, byte Code)> entries)
    {
        foreach (var (x, row, code) in entries)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(to, (ushort)x);
            BinaryPrimitives.WriteUInt16LittleEndian(to[2..], (ushort)row);
            to[4] = code;
            to = to[EntrySize..];
        }
        return to;
    }

    private static bool TryReadEntries(ref ReadOnlySpan<byte> from, Func<byte, bool> isSound, out List<(int X, int Row, byte Code)> entries)
    {
        entries = [];
        if (from.Length < 4 || BinaryPrimitives.ReadInt32LittleEndian(from) is var count && (count < 0 || (from.Length - 4) / EntrySize < count)) return false;
        entries.Capacity = count;
        for (from = from[4..]; entries.Count < count; from = from[EntrySize..])
        {
            var (x, row) = (BinaryPrimitives.ReadUInt16LittleEndian(from), BinaryPrimitives.ReadUInt16LittleEndian(from[2..]));
            if (x >= Land.Width || row >= Column.Height || !isSound(from[4])) return false;
            entries.Add((x, row, from[4]));
        }
        return true;
    }
}
