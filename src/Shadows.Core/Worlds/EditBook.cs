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

    private readonly Dictionary<DimensionId, Dictionary<int, Dictionary<int, Tile>>> _pages = [];
    private readonly Dictionary<int, HashSet<DimensionId>> _byStretch = [];

    public IReadOnlyCollection<DimensionId> Touched => _pages.Keys;

    public int CountIn(DimensionId id) => _pages.TryGetValue(id, out var page) ? page.Values.Sum(c => c.Count) : 0;

    public void Record(DimensionId id, int x, int row, Tile tile)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, Column.Height);
        x = Land.Around(x);
        if (!_pages.TryGetValue(id, out var page)) _pages[id] = page = [];
        if (!page.TryGetValue(x, out var column)) page[x] = column = [];
        column[row] = tile;
        if (!_byStretch.TryGetValue(x / Stretch, out var here)) _byStretch[x / Stretch] = here = [];
        here.Add(id);
    }

    /// <summary>Forgets one dimension. A visitor does this with dimensions they have left far behind.</summary>
    internal void Drop(DimensionId id)
    {
        if (!_pages.Remove(id)) return;
        foreach (var here in _byStretch.Values) here.Remove(id);
    }

    /// <summary>What somebody last left at a square, or null if nobody has touched it.</summary>
    internal Tile? At(DimensionId id, int x, int row) =>
        _pages.TryGetValue(id, out var page) && page.TryGetValue(Land.Around(x), out var column) && column.TryGetValue(row, out var tile) ? tile : null;

    internal IEnumerable<(int X, int Row, Tile Tile)> In(DimensionId id) =>
        _pages.TryGetValue(id, out var page) ? page.SelectMany(c => c.Value.Select(e => (c.Key, e.Key, e.Value))) : [];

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
        if (!_pages.TryGetValue(column.Dimension, out var page) || !page.TryGetValue(column.X, out var changes)) return;
        foreach (var (row, tile) in changes) column.SetPlaced(row, tile);
    }

    private const int HeaderSize = 12;
    private const int EntrySize = 5;
    private const uint Mark = 0x57444853; // "SHDW"

    /// <summary>One dimension's changes as bytes, for a file or a network message.</summary>
    public byte[] Pack(DimensionId id)
    {
        var changes = In(id).OrderBy(e => (e.X, e.Row)).ToArray();
        var bytes = new byte[HeaderSize + changes.Length * EntrySize];
        var span = bytes.AsSpan();
        BinaryPrimitives.WriteUInt32LittleEndian(span, Mark);
        BinaryPrimitives.WriteInt32LittleEndian(span[4..], Land.Version);
        BinaryPrimitives.WriteInt32LittleEndian(span[8..], changes.Length);
        var at = HeaderSize;
        foreach (var (x, row, tile) in changes)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(span[at..], (ushort)x);
            BinaryPrimitives.WriteUInt16LittleEndian(span[(at + 2)..], (ushort)row);
            span[at + 4] = (byte)tile;
            at += EntrySize;
        }
        return bytes;
    }

    /// <summary>Reads what <see cref="Pack"/> wrote into a dimension nobody has touched. Returns false, and changes nothing, if the bytes aren't sound.</summary>
    public bool TryUnpack(DimensionId id, ReadOnlySpan<byte> bytes)
    {
        if (_pages.ContainsKey(id)) return false;
        if (bytes.Length < HeaderSize || BinaryPrimitives.ReadUInt32LittleEndian(bytes) != Mark) return false;
        if (BinaryPrimitives.ReadInt32LittleEndian(bytes[4..]) != Land.Version) return false;
        var count = BinaryPrimitives.ReadInt32LittleEndian(bytes[8..]);
        if (count < 0 || bytes.Length - HeaderSize != (long)count * EntrySize) return false;

        var changes = new List<(int X, int Row, Tile Tile)>(count);
        for (var at = HeaderSize; at < bytes.Length; at += EntrySize)
        {
            var x = BinaryPrimitives.ReadUInt16LittleEndian(bytes[at..]);
            var row = BinaryPrimitives.ReadUInt16LittleEndian(bytes[(at + 2)..]);
            var tile = (Tile)bytes[at + 4];
            if (x >= Land.Width || row >= Column.Height || !Enum.IsDefined(tile)) return false;
            changes.Add((x, row, tile));
        }
        foreach (var (x, row, tile) in changes) Record(id, x, row, tile);
        return true;
    }
}
